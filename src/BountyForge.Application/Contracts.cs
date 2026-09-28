using BountyForge.Domain;

namespace BountyForge.Application;

public sealed record ManualImportRequest(string? Url, string? Title, string Description);
public sealed record ProviderResult(string Provider, string ProviderId, string Title, string Description, string Url, string? Organization, DateTimeOffset? PublishedAt);
public sealed record AnalysisProgress(string Type, string Message, Guid? OpportunityId = null);

public interface IBountyProvider
{
    string Name { get; }
    Task<IReadOnlyList<ProviderResult>> DiscoverAsync(CancellationToken cancellationToken);
}

public interface IOpportunityStore
{
    Task<IReadOnlyList<BountyOpportunity>> ListAsync(CancellationToken cancellationToken);
    Task<BountyOpportunity?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<BountyOpportunity> AddAsync(BountyOpportunity opportunity, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}

public interface IActivityPublisher
{
    Task PublishAsync(AnalysisProgress progress, CancellationToken cancellationToken);
}

public static class DefaultSkillProfile
{
    public static readonly IReadOnlyDictionary<string, int> Values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["C#"] = 10, [".NET"] = 10, ["ASP.NET Core"] = 10, ["REST API"] = 9,
        ["Backend"] = 9, ["SQL"] = 8, ["React"] = 7, ["TypeScript"] = 7,
        ["AI Agents"] = 10, ["LLM"] = 9, ["RAG"] = 9, ["Automation"] = 9,
        ["System Integration"] = 10, ["Security"] = 7, ["Testing"] = 8,
        ["DevOps"] = 6, ["Solana"] = 4, ["Rust"] = 2, ["Smart Contracts"] = 2,
        ["Graphic Design"] = 1, ["Marketing"] = 1
    };
}

public sealed class RankingOptions
{
    public double SkillFit { get; set; } = .28;
    public double RewardEfficiency { get; set; } = .22;
    public double AiAssist { get; set; } = .14;
    public double PaymentQuality { get; set; } = .12;
    public double KycPreference { get; set; } = .08;
    public double SourceReliability { get; set; } = .08;
    public double Competition { get; set; } = .08;
}

public sealed class BountyForgeOptions
{
    public int ScanIntervalMinutes { get; set; } = 60;
    public string ManagedRepositoriesRoot { get; set; } = ".bountyforge/repositories";
    public decimal MinimumRewardUsd { get; set; } = 50;
    public int MinimumSkillFit { get; set; } = 55;
    public string MaximumRisk { get; set; } = "Medium";
    public string[] PreferredCurrencies { get; set; } = ["USDC", "SOL"];
    public string[] PreferredCategories { get; set; } = ["Software", "AI", "API", "Security", "Automation", "Research"];
    public RankingOptions Ranking { get; set; } = new();
}
