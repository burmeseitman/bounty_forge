using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BountyForge.Application;

namespace BountyForge.Infrastructure;

public sealed class GitHubBountyProvider(HttpClient httpClient) : IBountyProvider
{
    public string Name => "GitHub";

    public async Task<IReadOnlyList<ProviderResult>> DiscoverAsync(CancellationToken cancellationToken)
    {
        var results = new Dictionary<long, ProviderResult>();
        foreach (var term in new[] { "USDC", "SOL" })
        {
            var query = Uri.EscapeDataString($"is:issue is:open bounty {term}");
            using var response = await httpClient.GetAsync($"search/issues?q={query}&sort=updated&order=desc&per_page=20", cancellationToken);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                throw new ProviderRateLimitException(response.Headers.RetryAfter?.ToString());
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException($"GitHub search returned {(int)response.StatusCode}: {detail[..Math.Min(detail.Length, 500)]}", null, response.StatusCode);
            }
            var data = await response.Content.ReadFromJsonAsync<SearchResponse>(cancellationToken: cancellationToken);
            foreach (var issue in data?.Items ?? [])
            {
                if (issue.PullRequest is not null || string.IsNullOrWhiteSpace(issue.Body)) continue;
                var combined = $"{issue.Title}\n{issue.Body}";
                if (!combined.Contains("bounty", StringComparison.OrdinalIgnoreCase) ||
                    !combined.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    !HasExplicitRewardOffer(issue.Title, issue.Body)) continue;
                var segments = issue.RepositoryUrl.Split('/', StringSplitOptions.RemoveEmptyEntries);
                var organization = segments.Length >= 2 ? segments[^2] : null;
                results[issue.Id] = new(Name, issue.Id.ToString(), issue.Title, issue.Body, issue.HtmlUrl, organization, issue.CreatedAt);
            }
        }
        return results.Values.ToList();
    }

    public static bool HasExplicitRewardOffer(string title, string body) =>
        OpportunityAnalyzer.TryExtractRewardOffer($"{title}\n{body}", out _, out _);

    private sealed record SearchResponse([property: JsonPropertyName("items")] GitHubIssue[] Items);
    private sealed record GitHubIssue(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("body")] string? Body,
        [property: JsonPropertyName("html_url")] string HtmlUrl,
        [property: JsonPropertyName("repository_url")] string RepositoryUrl,
        [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt,
        [property: JsonPropertyName("pull_request")] object? PullRequest);
}

public sealed class ProviderRateLimitException(string? retryAfter) : Exception($"Provider rate limit reached. Retry after: {retryAfter ?? "unspecified"}.");
