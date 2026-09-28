using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using BountyForge.Api;
using BountyForge.Application;
using BountyForge.Domain;
using BountyForge.Infrastructure;
using BountyForge.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper));
    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});
builder.Services.Configure<BountyForgeOptions>(builder.Configuration.GetSection("BountyForge"));
builder.Services.Configure<AiPromptOptions>(builder.Configuration.GetSection("AiPrompt"));
var connectionString = builder.Configuration.GetConnectionString("BountyForge") ?? "Data Source=bountyforge.db";
builder.Services.AddDbContext<BountyForgeDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddScoped<IOpportunityStore, OpportunityStore>();
builder.Services.AddScoped(sp =>
{
    var db = sp.GetRequiredService<BountyForgeDbContext>();
    var profile = db.SkillProfiles.AsNoTracking().ToDictionary(x => x.Skill, x => x.Weight, StringComparer.OrdinalIgnoreCase);
    var configured = sp.GetRequiredService<IOptions<BountyForgeOptions>>().Value;
    return new OpportunityAnalyzer(profile.Count == 0 ? null : profile, configured.Ranking);
});
builder.Services.AddSingleton<ManualOpportunityNormalizer>();
builder.Services.AddSingleton<DuplicateDetector>();
builder.Services.AddSingleton<CodingAgentPromptGenerator>();
builder.Services.AddSingleton(sp => new ManagedRepositoryCleaner(
    sp.GetRequiredService<IOptions<BountyForgeOptions>>().Value.ManagedRepositoriesRoot));
builder.Services.AddSingleton<ICodexCliPromptRunner>(sp => new CodexCliPromptRunner(
    sp.GetRequiredService<IOptions<AiPromptOptions>>().Value));
builder.Services.AddHttpClient("OpenAI", client =>
{
    client.BaseAddress = new Uri("https://api.openai.com/v1/");
    client.Timeout = TimeSpan.FromSeconds(90);
});
builder.Services.AddScoped(sp => new AiCodingAgentPromptGenerator(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("OpenAI"),
    sp.GetRequiredService<IOptions<AiPromptOptions>>().Value,
    sp.GetRequiredService<ICodexCliPromptRunner>(),
    sp.GetRequiredService<CodingAgentPromptGenerator>()));
builder.Services.AddScoped<DiscoveryRunner>();
builder.Services.AddTransient<SafeRetryHandler>();
builder.Services.AddHttpClient<GitHubBountyProvider>(client => ConfigureGitHubClient(client, builder.Configuration))
    .AddHttpMessageHandler<SafeRetryHandler>();
builder.Services.AddScoped<IBountyProvider>(sp => sp.GetRequiredService<GitHubBountyProvider>());
builder.Services.AddSignalR();
builder.Services.AddSingleton<IActivityPublisher, SignalRActivityPublisher>();
builder.Services.AddHostedService<OpportunityDiscoveryWorker>();
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(policy => policy.WithOrigins("http://localhost:5173", "https://localhost:5173").AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();
app.UseCors();
app.MapHealthChecks("/health");
app.MapHub<ActivityHub>("/hubs/activity");

await using (var scope = app.Services.CreateAsyncScope())
    await SeedData.InitializeAsync(scope.ServiceProvider.GetRequiredService<BountyForgeDbContext>());

var api = app.MapGroup("/api");
api.MapGet("/opportunities", async (BountyForgeDbContext db, string? currency, string? kyc, string? risk, int? minimumFit, int? minimumScore, CancellationToken ct) =>
{
    var items = await db.Opportunities.AsNoTracking().Include(x => x.Analysis).Include(x => x.Evidence).ToListAsync(ct);
    if (Enum.TryParse<RewardCurrency>(currency, true, out var currencyValue)) items = items.Where(x => x.RewardCurrency == currencyValue).ToList();
    if (string.Equals(kyc, "NO_KYC_ONLY", StringComparison.OrdinalIgnoreCase)) items = items.Where(x => x.KycStatus == KycStatus.NoKycConfirmed).ToList();
    else if (string.Equals(kyc, "NO_REQUIREMENT_FOUND", StringComparison.OrdinalIgnoreCase)) items = items.Where(x => x.KycStatus is KycStatus.NoKycConfirmed or KycStatus.Unknown).ToList();
    else if (Enum.TryParse<KycStatus>(kyc, true, out var kycValue)) items = items.Where(x => x.KycStatus == kycValue).ToList();
    if (Enum.TryParse<RiskLevel>(risk, true, out var riskValue)) items = items.Where(x => x.Analysis?.RiskLevel == riskValue).ToList();
    if (minimumFit.HasValue) items = items.Where(x => x.Analysis?.SkillFitScore >= minimumFit).ToList();
    if (minimumScore.HasValue) items = items.Where(x => x.Analysis?.OpportunityScore >= minimumScore).ToList();
    return items.OrderByDescending(x => x.Analysis?.OpportunityScore ?? 0);
});
api.MapGet("/opportunities/{id:guid}", async (Guid id, IOpportunityStore store, CancellationToken ct) => await store.GetAsync(id, ct) is { } item ? Results.Ok(item) : Results.NotFound());

api.MapPost("/opportunities/import", async (ManualImportRequest request, ManualOpportunityNormalizer normalizer, DuplicateDetector duplicates, OpportunityAnalyzer analyzer, BountyForgeDbContext db, IActivityPublisher activity, IHttpClientFactory clients, CancellationToken ct) =>
{
    var opportunity = normalizer.Normalize(await EnrichGitHubIssueAsync(request, clients, ct));
    if (duplicates.IsLikelyDuplicate(opportunity, await db.Opportunities.AsNoTracking().ToListAsync(ct)))
        return Results.Conflict(new { message = "A likely duplicate already exists. Review it instead of merging uncertain records automatically." });
    await activity.PublishAsync(new("import", $"Analyzing imported opportunity: {opportunity.Title}", opportunity.Id), ct);
    opportunity.Analysis = analyzer.Analyze(opportunity);
    DiscoveryRunner.AddEvidence(opportunity);
    db.Opportunities.Add(opportunity);
    await db.SaveChangesAsync(ct);
    await activity.PublishAsync(new("candidate", $"Analysis complete — score {opportunity.Analysis.OpportunityScore}", opportunity.Id), ct);
    return Results.Created($"/api/opportunities/{opportunity.Id}", opportunity);
});
api.MapPost("/providers/scan", async (DiscoveryRunner runner, CancellationToken ct) => Results.Ok(new { imported = await runner.RunAsync(ct) }));

api.MapPost("/opportunities/{id:guid}/start", async (Guid id, BountyForgeDbContext db, AiCodingAgentPromptGenerator prompts, IActivityPublisher activity, CancellationToken ct) =>
{
    var opportunity = await db.Opportunities.Include(x => x.Analysis).SingleOrDefaultAsync(x => x.Id == id, ct);
    if (opportunity is null) return Results.NotFound();
    if (opportunity.Analysis?.RiskLevel == RiskLevel.Critical) return Results.BadRequest(new { message = "Critical-risk opportunities cannot be started." });
    var existing = await db.WorkItems.AsNoTracking().FirstOrDefaultAsync(x => x.OpportunityId == id, ct);
    if (existing is not null) return Results.Conflict(new { message = "A work item already exists.", workItemId = existing.Id });
    var generatedPrompt = await prompts.GenerateAsync(opportunity, ct);
    var work = new BountyWorkItem
    {
        OpportunityId = id,
        Plan = "Review requirements, inspect repository, implement, test, document, and prepare manual submission.",
        ChecklistJson = JsonSerializer.Serialize(new[] { "Verify source and payment terms", "Confirm acceptance criteria", "Inspect scripts before execution", "Implement and test", "Security review", "User reviews and manually submits" }),
        CodingAgentPrompt = generatedPrompt.Prompt
    };
    opportunity.Status = OpportunityStatus.InProgress;
    db.WorkItems.Add(work);
    await db.SaveChangesAsync(ct);
    await activity.PublishAsync(new(
        generatedPrompt.AiGenerated ? "ai-prompt" : "prompt-fallback",
        generatedPrompt.AiGenerated
            ? $"Generated a coding-agent prompt with {generatedPrompt.Generator}."
            : $"Generated a fallback coding-agent prompt: {generatedPrompt.Warning}",
        opportunity.Id), ct);
    return Results.Created($"/api/work-items/{work.Id}", work);
});

api.MapGet("/work-items", async (BountyForgeDbContext db, CancellationToken ct) =>
    (await db.WorkItems.AsNoTracking().Include(x => x.Opportunity).Include(x => x.Payment).ToListAsync(ct)).OrderByDescending(x => x.StartedAtUtc));
api.MapGet("/work-items/{id:guid}", async (Guid id, BountyForgeDbContext db, CancellationToken ct) => await db.WorkItems.AsNoTracking().Include(x => x.Opportunity).ThenInclude(x => x.Analysis).Include(x => x.Payment).SingleOrDefaultAsync(x => x.Id == id, ct) is { } work ? Results.Ok(work) : Results.NotFound());
api.MapPost("/work-items/{id:guid}/prompt/regenerate", async (Guid id, BountyForgeDbContext db, AiCodingAgentPromptGenerator prompts, IActivityPublisher activity, CancellationToken ct) =>
{
    var work = await db.WorkItems.Include(x => x.Opportunity).ThenInclude(x => x.Analysis).SingleOrDefaultAsync(x => x.Id == id, ct);
    if (work is null) return Results.NotFound();
    var generatedPrompt = await prompts.GenerateAsync(work.Opportunity, ct);
    work.CodingAgentPrompt = generatedPrompt.Prompt;
    await db.SaveChangesAsync(ct);
    await activity.PublishAsync(new(
        generatedPrompt.AiGenerated ? "ai-prompt" : "prompt-fallback",
        generatedPrompt.AiGenerated
            ? $"Regenerated the coding-agent prompt with {generatedPrompt.Generator}."
            : $"Regenerated a fallback coding-agent prompt: {generatedPrompt.Warning}",
        work.OpportunityId), ct);
    return Results.Ok(new { work.CodingAgentPrompt, generatedPrompt.AiGenerated, generatedPrompt.Generator, generatedPrompt.Warning });
});
api.MapPatch("/work-items/{id:guid}", async (Guid id, WorkItemUpdate update, BountyForgeDbContext db, CancellationToken ct) =>
{
    var work = await db.WorkItems.Include(x => x.Opportunity).SingleOrDefaultAsync(x => x.Id == id, ct);
    if (work is null) return Results.NotFound();
    if (update.Status.HasValue) { work.Status = update.Status.Value; work.Opportunity.Status = update.Status.Value; }
    if (update.ActualHours.HasValue) work.ActualHours = update.ActualHours;
    if (update.SubmissionUrl is not null) work.SubmissionUrl = update.SubmissionUrl;
    if (update.SubmissionNotes is not null) work.SubmissionNotes = update.SubmissionNotes;
    if (update.Result is not null) work.Result = update.Result;
    await db.SaveChangesAsync(ct);
    return Results.Ok(work);
});
api.MapDelete("/work-items/{id:guid}", async (Guid id, BountyForgeDbContext db, ManagedRepositoryCleaner repositories, IActivityPublisher activity, CancellationToken ct) =>
{
    var work = await db.WorkItems.Include(x => x.Opportunity).Include(x => x.Payment).SingleOrDefaultAsync(x => x.Id == id, ct);
    if (work is null) return Results.NotFound();
    if (work.Status is OpportunityStatus.Submitted or OpportunityStatus.Won or OpportunityStatus.Paid)
        return Results.BadRequest(new { message = "Submitted, won, or paid work must be retained in the local ledger." });

    var cleanup = repositories.Delete(work.WorkingDirectory);
    if (!cleanup.CanRemoveWorkItem)
        return Results.Conflict(new { message = cleanup.Message });

    var opportunityId = work.OpportunityId;
    var title = work.Opportunity.Title;
    work.Opportunity.Status = work.Opportunity.DeadlineUtc is { } deadline && deadline <= DateTimeOffset.UtcNow
        ? OpportunityStatus.Expired
        : work.Opportunity.SourceAvailable ? OpportunityStatus.Candidate : OpportunityStatus.Watchlist;
    db.WorkItems.Remove(work);
    await db.SaveChangesAsync(ct);
    await activity.PublishAsync(new("work-cancelled", $"Cancelled local work: {title}. {cleanup.Message}", opportunityId), ct);
    return Results.Ok(new
    {
        workItemId = id,
        opportunityId,
        repositoryDeleted = cleanup.RepositoryDeleted,
        message = cleanup.Message
    });
});
api.MapPut("/work-items/{id:guid}/payment", async (Guid id, PaymentUpdate update, BountyForgeDbContext db, CancellationToken ct) =>
{
    var work = await db.WorkItems.Include(x => x.Payment).Include(x => x.Opportunity).SingleOrDefaultAsync(x => x.Id == id, ct);
    if (work is null) return Results.NotFound();
    var payment = work.Payment ?? new Payment { WorkItemId = id };
    payment.ExpectedAmount = update.ExpectedAmount; payment.ExpectedCurrency = update.ExpectedCurrency; payment.Status = update.Status;
    payment.WalletAddress = update.WalletAddress; payment.TransactionHash = update.TransactionHash; payment.PaidAtUtc = update.PaidAtUtc; payment.UsdValueAtPayment = update.UsdValueAtPayment;
    if (work.Payment is null) db.Payments.Add(payment);
    if (update.Status == PaymentStatus.Paid) work.Opportunity.Status = OpportunityStatus.Paid;
    await db.SaveChangesAsync(ct);
    return Results.Ok(payment);
});

api.MapGet("/dashboard", async (BountyForgeDbContext db, CancellationToken ct) =>
{
    var opportunities = await db.Opportunities.AsNoTracking().Include(x => x.Analysis).Where(x => !x.IsSimulation).ToListAsync(ct);
    var works = await db.WorkItems.AsNoTracking().Include(x => x.Payment).Include(x => x.Opportunity).Where(x => !x.Opportunity.IsSimulation).ToListAsync(ct);
    var paid = works.Where(x => x.Payment?.Status == PaymentStatus.Paid).ToList();
    var submitted = works.Count(x => x.Status is OpportunityStatus.Submitted or OpportunityStatus.Won or OpportunityStatus.Paid);
    var won = works.Count(x => x.Status is OpportunityStatus.Won or OpportunityStatus.Paid);
    var hours = works.Sum(x => x.ActualHours ?? 0);
    var actualPaid = paid.Sum(x => x.Payment?.UsdValueAtPayment ?? 0);
    return new
    {
        openOpportunities = opportunities.Count(x => x.Status is OpportunityStatus.Candidate or OpportunityStatus.Watchlist),
        highFitCandidates = opportunities.Count(x => x.Analysis?.SkillFitScore >= 80 && x.Status == OpportunityStatus.Candidate),
        potentialRewardsUsd = opportunities.Where(x => x.Status == OpportunityStatus.Candidate).Sum(x => x.EstimatedUsdValue ?? 0),
        estimatedExpectedValueUsd = opportunities.Where(x => x.Status == OpportunityStatus.Candidate).Sum(x => x.Analysis?.EstimatedExpectedValueUsd ?? 0),
        inProgress = works.Count(x => x.Status == OpportunityStatus.InProgress), submitted, won,
        actualPaidUsd = actualPaid, actualHours = hours, effectiveEarningsPerHour = hours > 0 ? actualPaid / hours : 0,
        successRate = submitted > 0 ? decimal.Round(won * 100m / submitted, 1) : 0
    };
});

api.MapGet("/settings/skills", async (BountyForgeDbContext db, CancellationToken ct) => await db.SkillProfiles.AsNoTracking().OrderByDescending(x => x.Weight).ToListAsync(ct));
api.MapPut("/settings/skills", async (List<SkillUpdate> updates, BountyForgeDbContext db, CancellationToken ct) =>
{
    foreach (var update in updates.Where(x => x.Weight is >= 0 and <= 10))
    {
        var item = await db.SkillProfiles.SingleOrDefaultAsync(x => x.Skill == update.Skill, ct);
        if (item is null) db.SkillProfiles.Add(new UserSkillProfile { Skill = update.Skill, Weight = update.Weight }); else item.Weight = update.Weight;
    }
    await db.SaveChangesAsync(ct);
    return Results.NoContent();
});
api.MapGet("/system", async (BountyForgeDbContext db, IOptions<AiPromptOptions> aiOptions, ICodexCliPromptRunner codexCli, CancellationToken ct) => new
{
    api = "ONLINE", database = await db.Database.CanConnectAsync(ct) ? "ONLINE" : "OFFLINE", signalR = "ONLINE",
    aiPrompt = new
    {
        status = GetAiPromptStatus(aiOptions.Value, codexCli),
        provider = aiOptions.Value.Provider,
        model = string.IsNullOrWhiteSpace(aiOptions.Value.Model) ? "Account default" : aiOptions.Value.Model
    },
    providers = await db.ProviderStates.AsNoTracking().ToListAsync(ct),
    recentEvents = (await db.AgentEvents.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CreatedAtUtc).Take(20)
});

app.Run();

static string GetAiPromptStatus(AiPromptOptions options, ICodexCliPromptRunner codexCli)
{
    if (!options.Enabled) return "DISABLED";
    if (string.Equals(options.Provider, "CodexCli", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(options.Provider, "codex-cli", StringComparison.OrdinalIgnoreCase))
        return codexCli.IsAvailable ? "READY" : "MISCONFIGURED";
    if (string.Equals(options.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase))
        return !string.IsNullOrWhiteSpace(options.OpenAiApiKey) && !string.IsNullOrWhiteSpace(options.Model)
            ? "READY"
            : "MISCONFIGURED";
    return "MISCONFIGURED";
}

static void ConfigureGitHubClient(HttpClient client, IConfiguration configuration)
{
    client.BaseAddress = new Uri("https://api.github.com/"); client.Timeout = TimeSpan.FromSeconds(20);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("BountyForge/1.0"); client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2026-03-10");
    var token = configuration["GitHub:Token"];
    if (!string.IsNullOrWhiteSpace(token)) client.DefaultRequestHeaders.Authorization = new("Bearer", token);
}

static async Task<ManualImportRequest> EnrichGitHubIssueAsync(ManualImportRequest request, IHttpClientFactory clients, CancellationToken ct)
{
    if (!string.IsNullOrWhiteSpace(request.Description) || string.IsNullOrWhiteSpace(request.Url)) return request;
    var match = Regex.Match(request.Url, @"^https://github\.com/([^/]+)/([^/]+)/issues/(\d+)(?:[/?#].*)?$", RegexOptions.IgnoreCase);
    if (!match.Success) throw new BadHttpRequestException("Paste the bounty description when importing a non-GitHub URL.");
    var client = clients.CreateClient(nameof(GitHubBountyProvider));
    var issue = await client.GetFromJsonAsync<GitHubIssueImport>($"repos/{match.Groups[1].Value}/{match.Groups[2].Value}/issues/{match.Groups[3].Value}", ct)
        ?? throw new BadHttpRequestException("GitHub issue could not be read.");
    return request with { Title = request.Title ?? issue.Title, Description = issue.Body ?? string.Empty };
}

public sealed record WorkItemUpdate(OpportunityStatus? Status, decimal? ActualHours, string? SubmissionUrl, string? SubmissionNotes, string? Result);
public sealed record PaymentUpdate(decimal? ExpectedAmount, RewardCurrency ExpectedCurrency, PaymentStatus Status, string? WalletAddress, string? TransactionHash, DateTimeOffset? PaidAtUtc, decimal? UsdValueAtPayment);
public sealed record SkillUpdate(string Skill, int Weight);
public sealed record GitHubIssueImport([property: JsonPropertyName("title")] string Title, [property: JsonPropertyName("body")] string? Body);
public partial class Program;
