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
        var startedOpportunityIds = await db.WorkItems.AsNoTracking().Select(x => x.OpportunityId).ToHashSetAsync(cancellationToken);
        var invalidGitHubImports = existing
            .Where(x => x.Provider.Equals("GitHub", StringComparison.OrdinalIgnoreCase) &&
                        !GitHubBountyProvider.HasExplicitRewardOffer(x.Title, x.Description) &&
                        (!startedOpportunityIds.Contains(x.Id) ||
                         x.RewardAmount is not null ||
                         x.RewardCurrency != RewardCurrency.Unknown ||
                         x.EstimatedUsdValue is not null))
            .ToList();
        if (invalidGitHubImports.Count > 0)
        {
            var unstartedImports = invalidGitHubImports.Where(x => !startedOpportunityIds.Contains(x.Id)).ToList();
            var unstartedIds = unstartedImports.Select(x => x.Id).ToHashSet();
            db.Opportunities.RemoveRange(unstartedImports);
            existing.RemoveAll(x => unstartedIds.Contains(x.Id));

            var startedIds = invalidGitHubImports.Where(x => startedOpportunityIds.Contains(x.Id)).Select(x => x.Id).ToHashSet();
            var retainedStartedImports = await db.Opportunities
                .Include(x => x.Analysis)
                .Include(x => x.Evidence)
                .Where(x => startedIds.Contains(x.Id))
                .ToListAsync(cancellationToken);
            foreach (var opportunity in retainedStartedImports)
            {
                var workStatus = opportunity.Status;
                opportunity.RewardAmount = null;
                opportunity.RewardCurrency = RewardCurrency.Unknown;
                opportunity.EstimatedUsdValue = null;
                var previousAnalysis = opportunity.Analysis;
                var correctedAnalysis = analyzer.Analyze(opportunity);
                opportunity.Status = workStatus;
                if (previousAnalysis is not null)
                {
                    correctedAnalysis.Id = previousAnalysis.Id;
                    correctedAnalysis.OpportunityId = opportunity.Id;
                    db.Entry(previousAnalysis).CurrentValues.SetValues(correctedAnalysis);
                    opportunity.Analysis = previousAnalysis;
                }
                else
                {
                    opportunity.Analysis = correctedAnalysis;
                }
                db.SourceEvidence.RemoveRange(opportunity.Evidence.Where(x => x.EvidenceType == EvidenceType.Reward));
            }

            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Removed {RemovedCount} unstarted GitHub listings and corrected {RetainedCount} started listings without an explicit reward offer",
                unstartedImports.Count,
                retainedStartedImports.Count);
            await activity.PublishAsync(new(
                "discovery-cleanup",
                $"Removed {unstartedImports.Count} unstarted GitHub listings and corrected {retainedStartedImports.Count} started listings without an explicit reward offer."), cancellationToken);
        }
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
