using BountyForge.Application;
using BountyForge.Domain;
using Microsoft.EntityFrameworkCore;

namespace BountyForge.Infrastructure;

public static class SeedData
{
    public static async Task InitializeAsync(BountyForgeDbContext db, CancellationToken cancellationToken = default)
    {
        if (db.Database.IsRelational()) await db.Database.MigrateAsync(cancellationToken);
        else await db.Database.EnsureCreatedAsync(cancellationToken);
        if (!await db.SkillProfiles.AnyAsync(cancellationToken))
        {
            db.SkillProfiles.AddRange(DefaultSkillProfile.Values.Select(x => new UserSkillProfile { Skill = x.Key, Weight = x.Value }));
        }
        if (!await db.ProviderStates.AnyAsync(cancellationToken))
        {
            db.ProviderStates.Add(new ProviderState { Name = "GitHub", Status = ProviderHealthStatus.Offline });
            db.ProviderStates.Add(new ProviderState { Name = "Manual Import", Status = ProviderHealthStatus.Online });
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
