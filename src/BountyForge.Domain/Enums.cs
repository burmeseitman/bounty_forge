namespace BountyForge.Domain;

public enum KycStatus { NoKycConfirmed, KycRequired, KycPossible, Unknown }
public enum RewardCurrency { Usdc, Usdt, Sol, Eth, Btc, OtherStablecoin, ProjectToken, Fiat, Unknown }
public enum PaymentType { DirectWallet, Escrow, PlatformPayment, ManualSponsorPayment, Unknown }
public enum RiskLevel { Low, Medium, High, Critical, Unknown }
public enum CompetitionType { FixedTask, OpenBounty, Competition, Hackathon, Grant, BugBounty, Unknown }
public enum Confidence { Low, Medium, High, Unknown }
public enum OpportunityStatus { Discovered, Normalizing, Verifying, Analyzing, Candidate, Watchlist, Selected, InProgress, ReadyForReview, Submitted, Won, Lost, Paid, Expired, Rejected, ScamRisk }
public enum AiAssistLevel { Low, Medium, High, VeryHigh }
public enum PaymentStatus { NotApplicable, Pending, WonAwaitingPayment, Paid, Disputed, Failed }
public enum ProviderHealthStatus { Online, Degraded, RateLimited, Offline, AuthRequired }
public enum EvidenceType { Kyc, Reward, Currency, Deadline, Sponsor, PaymentNetwork, PaymentMethod, Risk, Source }

