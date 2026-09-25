using BountyForge.Application;
using BountyForge.Domain;
using BountyForge.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BountyForge.Workers;

public sealed class DiscoveryRunner(
    IEnumerable<IBountyProvider> providers,
    BountyForgeDbContext db,
    OpportunityAnalyzer analyzer,
    DuplicateDetector duplicateDetector,
    IActivityPublisher activity,
    ILogger<DiscoveryRunner> logger)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var imported = 0;
        var existing = await db.Opportunities.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var provider in providers)
        {
            var state = await db.ProviderStates.SingleOrDefaultAsync(x => x.Name == provider.Name, cancellationToken);
            if (state is null) { state = new ProviderState { Name = provider.Name }; db.ProviderStates.Add(state); }
            state.LastAttemptUtc = DateTimeOffset.UtcNow;
            try
            {
                await activity.PublishAsync(new("provider-scan", $"Scanning {provider.Name}…"), cancellationToken);
                var found = await provider.DiscoverAsync(cancellationToken);
                state.RequestsToday += 1;
                foreach (var item in found)
                {
                    var opportunity = new BountyOpportunity
                    {
                        Provider = item.Provider, ProviderOpportunityId = item.ProviderId, Title = item.Title,
                        Description = ManualOpportunityNormalizer.Sanitize(item.Description), SourceUrl = item.Url,
                        RawSourceReference = item.Url, Organization = item.Organization, PublishedAtUtc = item.PublishedAt,
                        SourceReliability = Confidence.Medium, Status = OpportunityStatus.Analyzing
                    };
                    if (duplicateDetector.IsLikelyDuplicate(opportunity, existing)) continue;
                    await activity.PublishAsync(new("analysis", $"Analyzing payment, KYC, fit, effort, and risk: {opportunity.Title}", opportunity.Id), cancellationToken);
                    opportunity.Analysis = analyzer.Analyze(opportunity);
                    AddEvidence(opportunity);
                    db.Opportunities.Add(opportunity);
                    existing.Add(opportunity);
                    imported++;
                    await activity.PublishAsync(new("candidate", $"Opportunity score: {opportunity.Analysis.OpportunityScore} — {opportunity.Title}", opportunity.Id), cancellationToken);
                }
                state.Status = ProviderHealthStatus.Online;
                state.LastSuccessfulScanUtc = DateTimeOffset.UtcNow;
                state.LastError = null;
            }
            catch (ProviderRateLimitException ex)
            {
                state.Status = ProviderHealthStatus.RateLimited;
                state.LastError = ex.Message;
                logger.LogWarning(ex, "Provider {Provider} is rate limited", provider.Name);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                state.Status = ProviderHealthStatus.Degraded;
                state.LastError = ex.Message[..Math.Min(ex.Message.Length, 1000)];
                logger.LogError(ex, "Provider {Provider} scan failed", provider.Name);
            }
            await db.SaveChangesAsync(cancellationToken);
        }
        return imported;
    }

    public static void AddEvidence(BountyOpportunity opportunity)
    {
        opportunity.Evidence.Add(new SourceEvidence { EvidenceType = EvidenceType.Source, SourceUrl = opportunity.SourceUrl, ExtractedText = $"Imported from {opportunity.Provider}: {opportunity.Title}", Confidence = opportunity.SourceReliability });
        opportunity.Evidence.Add(new SourceEvidence { EvidenceType = EvidenceType.Kyc, SourceUrl = opportunity.SourceUrl, ExtractedText = opportunity.KycEvidence, Confidence = opportunity.KycStatus == KycStatus.Unknown ? Confidence.Unknown : Confidence.Medium });
        if (opportunity.RewardAmount is decimal reward)
            opportunity.Evidence.Add(new SourceEvidence { EvidenceType = EvidenceType.Reward, SourceUrl = opportunity.SourceUrl, ExtractedText = $"Listing text indicates {reward} {opportunity.RewardCurrency}.", Confidence = Confidence.Medium });
    }
}
