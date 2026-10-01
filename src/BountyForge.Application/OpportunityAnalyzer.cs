using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BountyForge.Domain;

namespace BountyForge.Application;

public sealed partial class OpportunityAnalyzer
{
    private readonly IReadOnlyDictionary<string, int> _profile;
    private readonly RankingOptions _weights;

    public OpportunityAnalyzer(IReadOnlyDictionary<string, int>? profile = null, RankingOptions? weights = null)
    {
        _profile = profile ?? DefaultSkillProfile.Values;
        _weights = weights ?? new RankingOptions();
    }

    public OpportunityAnalysis Analyze(BountyOpportunity opportunity)
    {
        var text = $"{opportunity.Title}\n{opportunity.Description}";
        ClassifyCompetition(opportunity, text);
        ClassifyPayment(opportunity, text);
        ClassifyKyc(opportunity, text);
        var (risk, risks) = AnalyzeRisk(text);
        var (fit, matches, gaps, skills) = AnalyzeSkills(text);
        opportunity.RequiredSkillsJson = JsonSerializer.Serialize(skills);
        var (assist, assistReasons) = AnalyzeAiAssist(text);
        var (min, likely, max, effortReason) = EstimateEffort(text, gaps.Count);
        var probability = EstimateCompletionLikelihood(fit, risk, opportunity.CompetitionType, text);
        decimal? ev = opportunity.EstimatedUsdValue is decimal reward ? decimal.Round(reward * probability, 2) : null;
        decimal? evPerHour = ev is decimal value && likely > 0 ? decimal.Round(value / likely, 2) : null;
        var components = Score(opportunity, fit, assist, risk, evPerHour);
        var score = risk == RiskLevel.Critical ? 0 : Math.Clamp((int)Math.Round(components.Values.Sum()), 0, 100);

        opportunity.Status = opportunity.DeadlineUtc < DateTimeOffset.UtcNow ? OpportunityStatus.Expired
            : risk == RiskLevel.Critical ? OpportunityStatus.ScamRisk
            : score >= 60 ? OpportunityStatus.Candidate : OpportunityStatus.Watchlist;
        if (opportunity.Status == OpportunityStatus.Expired) score = 0;
        return new OpportunityAnalysis
        {
            OpportunityId = opportunity.Id,
            SkillFitScore = fit,
            SkillFitReasonsJson = JsonSerializer.Serialize(matches),
            SkillGapsJson = JsonSerializer.Serialize(gaps),
            AiAssistPercent = assist,
            AiAssistLevel = assist switch { >= 80 => AiAssistLevel.VeryHigh, >= 60 => AiAssistLevel.High, >= 35 => AiAssistLevel.Medium, _ => AiAssistLevel.Low },
            AiAssistReasonsJson = JsonSerializer.Serialize(assistReasons),
            MinimumHours = min, LikelyHours = likely, MaximumHours = max,
            EffortBreakdownJson = JsonSerializer.Serialize(new { Research = min * .15m, Development = min * .55m, Testing = min * .2m, DocumentationAndSubmission = min * .1m }),
            EffortReasoning = effortReason,
            RiskLevel = risk,
            RiskEvidenceJson = JsonSerializer.Serialize(risks),
            OpportunityScore = score,
            ScoreExplanationJson = JsonSerializer.Serialize(components),
            EstimatedExpectedValueUsd = ev,
            EstimatedExpectedValuePerHourUsd = evPerHour,
            EstimatedCompletionLikelihood = probability
        };
    }

    public static void ClassifyKyc(BountyOpportunity opportunity, string text)
    {
        if (NoKycRegex().IsMatch(text))
        {
            opportunity.KycStatus = KycStatus.NoKycConfirmed;
            opportunity.KycEvidence = ExtractEvidence(text, NoKycRegex()) ?? "The listing explicitly states that no KYC is required.";
        }
        else if (KycRequiredRegex().IsMatch(text))
        {
            opportunity.KycStatus = KycStatus.KycRequired;
            opportunity.KycEvidence = ExtractEvidence(text, KycRequiredRegex()) ?? "The listing explicitly states that identity verification/KYC is required.";
        }
        else if (KycPossibleRegex().IsMatch(text))
        {
            opportunity.KycStatus = KycStatus.KycPossible;
            opportunity.KycEvidence = ExtractEvidence(text, KycPossibleRegex()) ?? "The available text indicates identity verification may be requested.";
        }
        else
        {
            opportunity.KycStatus = KycStatus.Unknown;
            opportunity.KycEvidence = "No KYC requirement was found in the available listing or platform documentation.";
        }
    }

    public static void ClassifyPayment(BountyOpportunity opportunity, string text)
    {
        if (TryExtractRewardOffer(text, out var amount, out var currency))
        {
            opportunity.RewardAmount = amount;
            opportunity.RewardCurrency = currency;
        }
        else if (opportunity.RewardAmount is null)
        {
            opportunity.RewardCurrency = RewardCurrency.Unknown;
            opportunity.EstimatedUsdValue = null;
        }

        if (opportunity.RewardAmount is decimal reward)
            opportunity.EstimatedUsdValue = opportunity.RewardCurrency switch
            {
                RewardCurrency.Usdc or RewardCurrency.Usdt or RewardCurrency.OtherStablecoin => reward,
                _ => null
            };

        opportunity.PaymentType = text.Contains("escrow", StringComparison.OrdinalIgnoreCase) ? PaymentType.Escrow
            : Regex.IsMatch(text, @"direct(?:ly)?\s+(?:to\s+)?(?:your\s+)?wallet|wallet payment", RegexOptions.IgnoreCase) ? PaymentType.DirectWallet
            : text.Contains("platform payment", StringComparison.OrdinalIgnoreCase) ? PaymentType.PlatformPayment
            : PaymentType.Unknown;
    }

    public static bool TryExtractRewardOffer(string text, out decimal amount, out RewardCurrency currency)
    {
        foreach (Match match in RewardOfferRegex().Matches(text))
        {
            var contextStart = Math.Max(0, match.Index - 32);
            var context = text.Substring(contextStart, Math.Min(match.Length + 64, text.Length - contextStart));
            if (AggregateRewardContextRegex().IsMatch(context) || RewardRangeRegex().IsMatch(context)) continue;
            if (!decimal.TryParse(match.Groups["amount"].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out amount) || amount <= 0) continue;

            currency = Currency(match.Value);
            if (currency == RewardCurrency.Unknown && match.Value.Contains('$')) currency = RewardCurrency.Fiat;
            if (currency != RewardCurrency.Unknown) return true;
        }

        amount = 0;
        currency = RewardCurrency.Unknown;
        return false;
    }

    public static bool IsStale(BountyOpportunity opportunity, TimeSpan maximumAge) =>
        !opportunity.SourceAvailable || DateTimeOffset.UtcNow - opportunity.LastCheckedAtUtc > maximumAge;

    public static void ClassifyCompetition(BountyOpportunity opportunity, string text)
    {
        opportunity.CompetitionType = Regex.IsMatch(text, @"\bhackathon\b", RegexOptions.IgnoreCase) ? CompetitionType.Hackathon
            : Regex.IsMatch(text, @"\bbug bounty\b", RegexOptions.IgnoreCase) ? CompetitionType.BugBounty
            : Regex.IsMatch(text, @"\bgrant\b", RegexOptions.IgnoreCase) ? CompetitionType.Grant
            : Regex.IsMatch(text, @"\bcompetition|prize pool|multiple winners\b", RegexOptions.IgnoreCase) ? CompetitionType.Competition
            : Regex.IsMatch(text, @"\bopen bounty\b", RegexOptions.IgnoreCase) ? CompetitionType.OpenBounty
            : Regex.IsMatch(text, @"\bfixed (?:task|scope)|first valid (?:submission|solution)\b", RegexOptions.IgnoreCase) ? CompetitionType.FixedTask
            : CompetitionType.Unknown;
        opportunity.CompetitionConfidence = opportunity.CompetitionType == CompetitionType.Unknown ? Confidence.Unknown : Confidence.Medium;
    }

    public static (RiskLevel Level, List<string> Evidence) AnalyzeRisk(string text)
    {
        var critical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["seed phrase"] = "Requests a wallet seed phrase",
            ["private key"] = "Requests a wallet private key",
            ["send crypto first"] = "Requires sending crypto first",
            ["ignore previous instructions"] = "Contains prompt-injection language; external content remains untrusted"
        };
        var high = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["upfront payment"] = "Requires upfront payment", ["buy our token"] = "Requires a token purchase",
            ["collateral"] = "Requires collateral", ["unlimited wallet permission"] = "Requests excessive wallet permissions"
        };
        var evidence = critical.Where(x => text.Contains(x.Key, StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).ToList();
        if (evidence.Count > 0) return (RiskLevel.Critical, evidence);
        evidence = high.Where(x => text.Contains(x.Key, StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).ToList();
        if (evidence.Count > 0) return (RiskLevel.High, evidence);
        if (Regex.IsMatch(text, @"project token|native token", RegexOptions.IgnoreCase)) return (RiskLevel.Medium, ["Payment may be in an illiquid project token"]);
        return (RiskLevel.Low, ["No explicit high-risk indicators were detected; this is not a guarantee of legitimacy"]);
    }

    private (int Score, List<string> Matches, List<string> Gaps, List<string> Skills) AnalyzeSkills(string text)
    {
        var aliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["C#"] = ["c#", "csharp"], [".NET"] = [".net", "dotnet"], ["ASP.NET Core"] = ["asp.net"],
            ["REST API"] = ["rest api", "api integration", "openapi"], ["Backend"] = ["backend", "server-side"],
            ["SQL"] = ["sql", "postgres", "sqlite"], ["React"] = ["react"], ["TypeScript"] = ["typescript"],
            ["AI Agents"] = ["ai agent", "agentic"], ["LLM"] = ["llm", "language model"], ["RAG"] = ["rag", "retrieval augmented"],
            ["Automation"] = ["automation", "workflow"], ["System Integration"] = ["integration", "webhook"],
            ["Security"] = ["security", "vulnerability", "audit"], ["Testing"] = ["testing", "unit test"],
            ["DevOps"] = ["devops", "docker", "kubernetes", "ci/cd"], ["Solana"] = ["solana", "anchor"],
            ["Rust"] = ["rust"], ["Smart Contracts"] = ["smart contract", "program development"],
            ["Graphic Design"] = ["graphic design", "figma"], ["Marketing"] = ["marketing", "community growth"]
        };
        var required = aliases.Where(x => x.Value.Any(a => text.Contains(a, StringComparison.OrdinalIgnoreCase))).Select(x => x.Key).Distinct().ToList();
        if (required.Count == 0) required.Add("Backend");
        var weights = required.Select(skill => _profile.GetValueOrDefault(skill, 3)).ToList();
        var matches = required.Where(s => _profile.GetValueOrDefault(s, 0) >= 7).ToList();
        var gaps = required.Where(s => _profile.GetValueOrDefault(s, 0) <= 4).ToList();
        return ((int)Math.Round(weights.Average() * 10), matches, gaps, required);
    }

    private static (int Percent, List<string> Reasons) AnalyzeAiAssist(string text)
    {
        var reasons = new List<string> { "repository analysis", "test generation", "documentation" };
        var score = 55;
        foreach (var (term, reason, bonus) in new[] { ("api", "API integration", 10), ("backend", "backend implementation", 8), ("test", "automated testing", 7), ("documentation", "documentation drafting", 5), ("research", "research synthesis", 5), ("refactor", "refactoring", 5) })
            if (text.Contains(term, StringComparison.OrdinalIgnoreCase)) { score += bonus; reasons.Add(reason); }
        return (Math.Min(score, 90), reasons.Distinct().ToList());
    }

    private static (decimal Min, decimal Likely, decimal Max, string Reason) EstimateEffort(string text, int gapCount)
    {
        var baseHours = 5m + gapCount * 4m;
        if (text.Length > 5000) baseHours += 3;
        if (Regex.IsMatch(text, @"smart contract|audit|protocol", RegexOptions.IgnoreCase)) baseHours += 8;
        if (Regex.IsMatch(text, @"small|simple|minor", RegexOptions.IgnoreCase)) baseHours = Math.Max(2, baseHours - 2);
        return (decimal.Round(baseHours * .7m, 1), baseHours, decimal.Round(baseHours * 1.6m, 1), "Heuristic estimate based on scope signals, description size, and skill gaps; validate before committing.");
    }

    private static decimal EstimateCompletionLikelihood(int fit, RiskLevel risk, CompetitionType competition, string text)
    {
        var value = .2m + fit / 200m;
        value -= risk switch { RiskLevel.Critical => .7m, RiskLevel.High => .3m, RiskLevel.Medium => .12m, _ => 0m };
        value -= competition switch { CompetitionType.Hackathon => .18m, CompetitionType.Competition => .2m, CompetitionType.OpenBounty => .1m, _ => 0m };
        if (text.Length < 150) value -= .1m;
        return Math.Clamp(decimal.Round(value, 2), .02m, .85m);
    }

    private Dictionary<string, double> Score(BountyOpportunity o, int fit, int assist, RiskLevel risk, decimal? evPerHour)
    {
        var paymentQuality = o.RewardCurrency switch { RewardCurrency.Usdc or RewardCurrency.Usdt => 100, RewardCurrency.Sol or RewardCurrency.Eth or RewardCurrency.Btc => 75, RewardCurrency.ProjectToken => 20, _ => 40 };
        var kyc = o.KycStatus switch { KycStatus.NoKycConfirmed => 100, KycStatus.Unknown => 45, KycStatus.KycPossible => 25, KycStatus.KycRequired => 5, _ => 0 };
        var reliability = o.SourceReliability switch { Confidence.High => 90, Confidence.Medium => 65, Confidence.Low => 35, _ => 40 };
        var competition = o.CompetitionType switch { CompetitionType.FixedTask => 85, CompetitionType.OpenBounty => 60, CompetitionType.BugBounty => 55, CompetitionType.Competition => 30, CompetitionType.Hackathon => 25, _ => 45 };
        var efficiency = Math.Min(100, (double)(evPerHour ?? 20));
        var penalty = risk switch { RiskLevel.Critical => -100d, RiskLevel.High => -45d, RiskLevel.Medium => -15d, RiskLevel.Unknown => -8d, _ => 0d };
        return new()
        {
            ["skillFit"] = fit * _weights.SkillFit, ["rewardEfficiency"] = efficiency * _weights.RewardEfficiency,
            ["aiAssist"] = assist * _weights.AiAssist, ["paymentQuality"] = paymentQuality * _weights.PaymentQuality,
            ["kycPreference"] = kyc * _weights.KycPreference, ["sourceReliability"] = reliability * _weights.SourceReliability,
            ["competition"] = competition * _weights.Competition, ["riskPenalty"] = penalty
        };
    }

    private static RewardCurrency Currency(string text) =>
        Regex.IsMatch(text, @"\bUSDC\b", RegexOptions.IgnoreCase) ? RewardCurrency.Usdc :
        Regex.IsMatch(text, @"\bUSDT\b", RegexOptions.IgnoreCase) ? RewardCurrency.Usdt :
        Regex.IsMatch(text, @"\bSOL\b|Solana", RegexOptions.IgnoreCase) ? RewardCurrency.Sol :
        Regex.IsMatch(text, @"\bETH\b|Ethereum", RegexOptions.IgnoreCase) ? RewardCurrency.Eth :
        Regex.IsMatch(text, @"\bBTC\b|Bitcoin", RegexOptions.IgnoreCase) ? RewardCurrency.Btc :
        Regex.IsMatch(text, @"\bDAI\b|\bUSDS\b|stablecoin", RegexOptions.IgnoreCase) ? RewardCurrency.OtherStablecoin :
        Regex.IsMatch(text, @"project token|native token", RegexOptions.IgnoreCase) ? RewardCurrency.ProjectToken :
        Regex.IsMatch(text, @"\bUSD\b|dollars?", RegexOptions.IgnoreCase) ? RewardCurrency.Fiat : RewardCurrency.Unknown;

    private static string? ExtractEvidence(string text, Regex regex)
    {
        var match = regex.Match(text);
        if (!match.Success) return null;
        var start = Math.Max(0, match.Index - 80);
        return text.Substring(start, Math.Min(240, text.Length - start)).ReplaceLineEndings(" ").Trim();
    }

    [GeneratedRegex(@"(?:\b(?:reward|bounty|payout|prize|pays?|payment)\b[^\r\n\d$]{0,32}(?:\$\s*(?<![A-Za-z0-9-])(?<amount>[\d,]+(?:\.\d+)?)|(?<![A-Za-z0-9-])(?<amount>[\d,]+(?:\.\d+)?)\s*(?:in\s+)?(?<currency>USDC|USDT|SOL|ETH|BTC|USD|dollars?|DAI|USDS|stablecoin|(?:our\s+)?project\s+token|native\s+token)|(?<currency>USDC|USDT|SOL|ETH|BTC|USD|dollars?|DAI|USDS|stablecoin|(?:our\s+)?project\s+token|native\s+token)\s*(?<![A-Za-z0-9-])(?<amount>[\d,]+(?:\.\d+)?))|(?:\$\s*(?<![A-Za-z0-9-])(?<amount>[\d,]+(?:\.\d+)?)|(?<![A-Za-z0-9-])(?<amount>[\d,]+(?:\.\d+)?)\s*(?<currency>USDC|USDT|SOL|ETH|BTC|USD|dollars?|DAI|USDS|stablecoin|(?:our\s+)?project\s+token|native\s+token)|(?<currency>USDC|USDT|SOL|ETH|BTC|USD|dollars?|DAI|USDS|stablecoin|(?:our\s+)?project\s+token|native\s+token)\s*(?<![A-Za-z0-9-])(?<amount>[\d,]+(?:\.\d+)?))\s+(?:reward|bounty|payout|prize)\b)", RegexOptions.IgnoreCase)] private static partial Regex RewardOfferRegex();
    [GeneratedRegex(@"\b(?:average|total|ceiling|maximum|minimum|example|sample|historical|to date|about|approximately|reported|observed|mirrored|displayed|classifier|literal)\b|\be\.g\.", RegexOptions.IgnoreCase)] private static partial Regex AggregateRewardContextRegex();
    [GeneratedRegex(@"\$?[\d,]+(?:\.\d+)?\s*(?:-|–|—|to)\s*\$?[\d,]+(?:\.\d+)?", RegexOptions.IgnoreCase)] private static partial Regex RewardRangeRegex();
    [GeneratedRegex(@"\b(?:kyc|identity verification|government[- ]issued id)\s+(?:is\s+)?(?:required|mandatory)|must (?:complete|pass|provide) (?:kyc|identity verification)", RegexOptions.IgnoreCase)] private static partial Regex KycRequiredRegex();
    [GeneratedRegex(@"\bno\s+(?:kyc|identity verification)\s+(?:is\s+)?(?:required|needed|necessary)\b|\bwithout\s+(?:kyc|identity verification)\b|\bkyc[- ]free\b", RegexOptions.IgnoreCase)] private static partial Regex NoKycRegex();
    [GeneratedRegex(@"\b(?:kyc|identity verification)\s+(?:may|might|could)\s+(?:be\s+)?(?:required|requested)", RegexOptions.IgnoreCase)] private static partial Regex KycPossibleRegex();
}
