using System.Net;

namespace BountyForge.Api;

public sealed class SafeRetryHandler(ILogger<SafeRetryHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                if (attempt >= 2 || request.Method != HttpMethod.Get || response.StatusCode is not (HttpStatusCode.RequestTimeout or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout))
                    return response;
                response.Dispose();
            }
            catch (HttpRequestException ex) when (attempt < 2 && request.Method == HttpMethod.Get)
            {
                logger.LogWarning(ex, "Safe GET attempt {Attempt} failed; retrying", attempt + 1);
            }
            await Task.Delay(TimeSpan.FromMilliseconds(250 * Math.Pow(2, attempt)), cancellationToken);
        }
    }
}
