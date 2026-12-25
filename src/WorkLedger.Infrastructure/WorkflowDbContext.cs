using Microsoft.EntityFrameworkCore;
using WorkLedger.Core.Entities;

namespace WorkLedger.Infrastructure;

public class WorkflowDbContext(
    DbContextOptions<WorkflowDbContext> options,
    ITenantContext tenantContext) : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<WorkflowTemplate> Templates => Set<WorkflowTemplate>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tenant>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Slug).HasMaxLength(100);
            e.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<WorkflowTemplate>(e =>
        {
            e.HasQueryFilter(x => x.TenantId == tenantContext.TenantId);
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(100);
            e.Property(x => x.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<Submission>(e =>
        {
            e.HasQueryFilter(x => x.TenantId == tenantContext.TenantId);
            e.HasIndex(x => new { x.TenantId, x.IdempotencyKey })
             .IsUnique()
             .HasFilter("[IdempotencyKey] IS NOT NULL");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.CreatedByUserId).HasMaxLength(200);
            e.Property(x => x.CreatedByEmail).HasMaxLength(320);
            e.Property(x => x.IdempotencyKey).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Template)
             .WithMany()
             .HasForeignKey(x => x.TemplateId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditEvent>(e =>
        {
            e.HasQueryFilter(x => x.TenantId == tenantContext.TenantId);
            e.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId });
            e.Property(x => x.EntityType).HasMaxLength(200);
            e.Property(x => x.EntityId).HasMaxLength(200);
            e.Property(x => x.Action).HasMaxLength(100);
            e.Property(x => x.ActorUserId).HasMaxLength(200);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAuditEventsAreAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAuditEventsAreAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureAuditEventsAreAppendOnly()
    {
        var invalidAuditChange = ChangeTracker.Entries<AuditEvent>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted);

        if (invalidAuditChange)
            throw new InvalidOperationException("AuditEvent records are append-only.");
    }
}

public interface ITenantContext { Guid TenantId { get; } }