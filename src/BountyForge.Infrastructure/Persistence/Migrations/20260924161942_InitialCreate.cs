using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BountyForge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AgentEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Message = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    OpportunityId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Opportunities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    ProviderOpportunityId = table.Column<string>(type: "TEXT", maxLength: 240, nullable: true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    SourceUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    Organization = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    Category = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RequiredSkillsJson = table.Column<string>(type: "TEXT", nullable: false),
                    RewardAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 8, nullable: true),
                    RewardCurrency = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedUsdValue = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: true),
                    PaymentType = table.Column<int>(type: "INTEGER", nullable: false),
                    PaymentNetwork = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    KycStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    KycEvidence = table.Column<string>(type: "TEXT", nullable: false),
                    DeadlineUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    DiscoveredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastCheckedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CompetitionType = table.Column<int>(type: "INTEGER", nullable: false),
                    ApplicantCount = table.Column<int>(type: "INTEGER", nullable: true),
                    WinnerCount = table.Column<int>(type: "INTEGER", nullable: true),
                    CompetitionConfidence = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    SourceReliability = table.Column<int>(type: "INTEGER", nullable: false),
                    RawSourceReference = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    SourceAvailable = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsSimulation = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Opportunities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProviderStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    LastSuccessfulScanUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastAttemptUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    RequestsToday = table.Column<int>(type: "INTEGER", nullable: false),
                    RateLimitRemaining = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderStates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SkillProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Skill = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Weight = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Analyses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SkillFitScore = table.Column<int>(type: "INTEGER", nullable: false),
                    SkillFitReasonsJson = table.Column<string>(type: "TEXT", nullable: false),
                    SkillGapsJson = table.Column<string>(type: "TEXT", nullable: false),
                    AiAssistLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    AiAssistPercent = table.Column<int>(type: "INTEGER", nullable: false),
                    AiAssistReasonsJson = table.Column<string>(type: "TEXT", nullable: false),
                    MinimumHours = table.Column<decimal>(type: "TEXT", nullable: false),
                    LikelyHours = table.Column<decimal>(type: "TEXT", nullable: false),
                    MaximumHours = table.Column<decimal>(type: "TEXT", nullable: false),
                    EffortBreakdownJson = table.Column<string>(type: "TEXT", nullable: false),
                    EffortReasoning = table.Column<string>(type: "TEXT", nullable: false),
                    RiskLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    RiskEvidenceJson = table.Column<string>(type: "TEXT", nullable: false),
                    OpportunityScore = table.Column<int>(type: "INTEGER", nullable: false),
                    ScoreExplanationJson = table.Column<string>(type: "TEXT", nullable: false),
                    EstimatedExpectedValueUsd = table.Column<decimal>(type: "TEXT", nullable: true),
                    EstimatedExpectedValuePerHourUsd = table.Column<decimal>(type: "TEXT", nullable: true),
                    EstimatedCompletionLikelihood = table.Column<decimal>(type: "TEXT", nullable: false),
                    AnalyzedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Analyses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Analyses_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SourceEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EvidenceType = table.Column<int>(type: "INTEGER", nullable: false),
                    SourceUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    ExtractedText = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    ObservedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Confidence = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SourceEvidence_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    WorkingDirectory = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    Plan = table.Column<string>(type: "TEXT", nullable: false),
                    ChecklistJson = table.Column<string>(type: "TEXT", nullable: false),
                    ActualHours = table.Column<decimal>(type: "TEXT", nullable: true),
                    SubmissionUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    SubmissionNotes = table.Column<string>(type: "TEXT", nullable: true),
                    Result = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CodingAgentPrompt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkItems_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ExpectedAmount = table.Column<decimal>(type: "TEXT", nullable: true),
                    ExpectedCurrency = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    WalletAddress = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    TransactionHash = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    PaidAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    UsdValueAtPayment = table.Column<decimal>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Payments_WorkItems_WorkItemId",
                        column: x => x.WorkItemId,
                        principalTable: "WorkItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Analyses_OpportunityId",
                table: "Analyses",
                column: "OpportunityId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_Provider_ProviderOpportunityId",
                table: "Opportunities",
                columns: new[] { "Provider", "ProviderOpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_WorkItemId",
                table: "Payments",
                column: "WorkItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderStates_Name",
                table: "ProviderStates",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SkillProfiles_Skill",
                table: "SkillProfiles",
                column: "Skill",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceEvidence_OpportunityId",
                table: "SourceEvidence",
                column: "OpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkItems_OpportunityId",
                table: "WorkItems",
                column: "OpportunityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgentEvents");

            migrationBuilder.DropTable(
                name: "Analyses");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "ProviderStates");

            migrationBuilder.DropTable(
                name: "SkillProfiles");

            migrationBuilder.DropTable(
                name: "SourceEvidence");

            migrationBuilder.DropTable(
                name: "WorkItems");

            migrationBuilder.DropTable(
                name: "Opportunities");
        }
    }
}
