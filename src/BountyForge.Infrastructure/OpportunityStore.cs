using BountyForge.Application;
using BountyForge.Domain;
using Microsoft.EntityFrameworkCore;

namespace BountyForge.Infrastructure;

public sealed class OpportunityStore(BountyForgeDbContext db) : IOpportunityStore
{
    public async Task<IReadOnlyList<BountyOpportunity>> ListAsync(CancellationToken cancellationToken) =>
        await db.Opportunities.AsNoTracking().Include(x => x.Analysis).Include(x => x.Evidence)
            .OrderByDescending(x => x.Analysis == null ? 0 : x.Analysis.OpportunityScore).ToListAsync(cancellationToken);

    public Task<BountyOpportunity?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Opportunities.Include(x => x.Analysis).Include(x => x.Evidence).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<BountyOpportunity> AddAsync(BountyOpportunity opportunity, CancellationToken cancellationToken)
    {
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync(cancellationToken);
        return opportunity;
    }

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

