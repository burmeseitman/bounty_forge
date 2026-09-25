using BountyForge.Domain;
using Microsoft.EntityFrameworkCore;

namespace BountyForge.Infrastructure;

public sealed class BountyForgeDbContext(DbContextOptions<BountyForgeDbContext> options) : DbContext(options)
{
    public DbSet<BountyOpportunity> Opportunities => Set<BountyOpportunity>();
    public DbSet<OpportunityAnalysis> Analyses => Set<OpportunityAnalysis>();
    public DbSet<SourceEvidence> SourceEvidence => Set<SourceEvidence>();
    public DbSet<BountyWorkItem> WorkItems => Set<BountyWorkItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<UserSkillProfile> SkillProfiles => Set<UserSkillProfile>();
    public DbSet<ProviderState> ProviderStates => Set<ProviderState>();
    public DbSet<AgentEvent> AgentEvents => Set<AgentEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BountyOpportunity>().HasIndex(x => new { x.Provider, x.ProviderOpportunityId });
        modelBuilder.Entity<BountyOpportunity>().Property(x => x.RewardAmount).HasPrecision(18, 8);
        modelBuilder.Entity<BountyOpportunity>().Property(x => x.EstimatedUsdValue).HasPrecision(18, 2);
        modelBuilder.Entity<BountyOpportunity>().HasOne(x => x.Analysis).WithOne(x => x.Opportunity).HasForeignKey<OpportunityAnalysis>(x => x.OpportunityId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<SourceEvidence>().HasOne(x => x.Opportunity).WithMany(x => x.Evidence).HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<BountyWorkItem>().HasOne(x => x.Payment).WithOne(x => x.WorkItem).HasForeignKey<Payment>(x => x.WorkItemId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserSkillProfile>().HasIndex(x => x.Skill).IsUnique();
        modelBuilder.Entity<ProviderState>().HasIndex(x => x.Name).IsUnique();
    }
}

