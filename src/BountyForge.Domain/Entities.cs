using System.ComponentModel.DataAnnotations;

namespace BountyForge.Domain;

public sealed class BountyOpportunity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string Provider { get; set; } = "Manual";
    [MaxLength(240)] public string? ProviderOpportunityId { get; set; }
    [MaxLength(500)] public string Title { get; set; } = "Untitled opportunity";
    public string Description { get; set; } = string.Empty;
    [MaxLength(2048)] public string? SourceUrl { get; set; }
    [MaxLength(300)] public string? Organization { get; set; }
    [MaxLength(100)] public string Category { get; set; } = "Software";
    public string RequiredSkillsJson { get; set; } = "[]";
    public decimal? RewardAmount { get; set; }
    public RewardCurrency RewardCurrency { get; set; } = RewardCurrency.Unknown;
    public decimal? EstimatedUsdValue { get; set; }
    public PaymentType PaymentType { get; set; } = PaymentType.Unknown;
    [MaxLength(100)] public string? PaymentNetwork { get; set; }
    public KycStatus KycStatus { get; set; } = KycStatus.Unknown;
    public string KycEvidence { get; set; } = "No KYC requirement was found in the available listing or platform documentation.";
    public DateTimeOffset? DeadlineUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public DateTimeOffset DiscoveredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastCheckedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public CompetitionType CompetitionType { get; set; } = CompetitionType.Unknown;
    public int? ApplicantCount { get; set; }
    public int? WinnerCount { get; set; }
    public Confidence CompetitionConfidence { get; set; } = Confidence.Unknown;
    public OpportunityStatus Status { get; set; } = OpportunityStatus.Discovered;
    public Confidence SourceReliability { get; set; } = Confidence.Unknown;
    [MaxLength(2048)] public string? RawSourceReference { get; set; }
    public bool SourceAvailable { get; set; } = true;
    public bool IsSimulation { get; set; }
    public OpportunityAnalysis? Analysis { get; set; }
    public List<SourceEvidence> Evidence { get; set; } = [];
}

public sealed class OpportunityAnalysis
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public BountyOpportunity Opportunity { get; set; } = null!;
    public int SkillFitScore { get; set; }
    public string SkillFitReasonsJson { get; set; } = "[]";
    public string SkillGapsJson { get; set; } = "[]";
    public AiAssistLevel AiAssistLevel { get; set; }
    public int AiAssistPercent { get; set; }
    public string AiAssistReasonsJson { get; set; } = "[]";
    public decimal MinimumHours { get; set; }
    public decimal LikelyHours { get; set; }
    public decimal MaximumHours { get; set; }
    public string EffortBreakdownJson { get; set; } = "{}";
    public string EffortReasoning { get; set; } = string.Empty;
    public RiskLevel RiskLevel { get; set; } = RiskLevel.Unknown;
    public string RiskEvidenceJson { get; set; } = "[]";
    public int OpportunityScore { get; set; }
    public string ScoreExplanationJson { get; set; } = "{}";
    public decimal? EstimatedExpectedValueUsd { get; set; }
    public decimal? EstimatedExpectedValuePerHourUsd { get; set; }
    public decimal EstimatedCompletionLikelihood { get; set; }
    public DateTimeOffset AnalyzedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SourceEvidence
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public BountyOpportunity Opportunity { get; set; } = null!;
    public EvidenceType EvidenceType { get; set; }
    [MaxLength(2048)] public string? SourceUrl { get; set; }
    [MaxLength(2000)] public string ExtractedText { get; set; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Confidence Confidence { get; set; } = Confidence.Unknown;
}

public sealed class BountyWorkItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public BountyOpportunity Opportunity { get; set; } = null!;
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public OpportunityStatus Status { get; set; } = OpportunityStatus.InProgress;
    [MaxLength(1024)] public string? WorkingDirectory { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string Plan { get; set; } = string.Empty;
    public string ChecklistJson { get; set; } = "[]";
    public decimal? ActualHours { get; set; }
    [MaxLength(2048)] public string? SubmissionUrl { get; set; }
    public string? SubmissionNotes { get; set; }
    [MaxLength(100)] public string? Result { get; set; }
    public string CodingAgentPrompt { get; set; } = string.Empty;
    public Payment? Payment { get; set; }
}

public sealed class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkItemId { get; set; }
    public BountyWorkItem WorkItem { get; set; } = null!;
    public decimal? ExpectedAmount { get; set; }
    public RewardCurrency ExpectedCurrency { get; set; } = RewardCurrency.Unknown;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    [MaxLength(256)] public string? WalletAddress { get; set; }
    [MaxLength(256)] public string? TransactionHash { get; set; }
    public DateTimeOffset? PaidAtUtc { get; set; }
    public decimal? UsdValueAtPayment { get; set; }
}

public sealed class UserSkillProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(100)] public string Skill { get; set; } = string.Empty;
    public int Weight { get; set; }
}

public sealed class ProviderState
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string Name { get; set; } = string.Empty;
    public ProviderHealthStatus Status { get; set; } = ProviderHealthStatus.Offline;
    public DateTimeOffset? LastSuccessfulScanUtc { get; set; }
    public DateTimeOffset? LastAttemptUtc { get; set; }
    [MaxLength(1000)] public string? LastError { get; set; }
    public int RequestsToday { get; set; }
    public int? RateLimitRemaining { get; set; }
}

public sealed class AgentEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string Type { get; set; } = string.Empty;
    [MaxLength(500)] public string Message { get; set; } = string.Empty;
    public Guid? OpportunityId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
