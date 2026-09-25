using BountyForge.Application;
using BountyForge.Domain;
using BountyForge.Infrastructure;
using Microsoft.AspNetCore.SignalR;

namespace BountyForge.Api;

public sealed class ActivityHub : Hub;

public sealed class SignalRActivityPublisher(IHubContext<ActivityHub> hub, IServiceScopeFactory scopeFactory) : IActivityPublisher
{
    public async Task PublishAsync(AnalysisProgress progress, CancellationToken cancellationToken)
    {
        await hub.Clients.All.SendAsync("activity", progress, cancellationToken);
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BountyForgeDbContext>();
        db.AgentEvents.Add(new AgentEvent { Type = progress.Type, Message = progress.Message, OpportunityId = progress.OpportunityId });
        await db.SaveChangesAsync(cancellationToken);
    }
}
