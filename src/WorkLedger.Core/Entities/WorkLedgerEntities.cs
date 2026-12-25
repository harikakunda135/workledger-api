namespace WorkLedger.Core.Entities;

public interface ITenantEntity { Guid TenantId { get; set; } }

public enum SubmissionStatus { Draft, Submitted, InReview, Approved, Rejected }

public class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Slug { get; set; } // e.g., org / branch / clinic / merchant
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class WorkflowTemplate : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public required string Code { get; set; }      // e.g., MED-2026, SAFETY-AUDIT
    public required string Name { get; set; }
    public required string SchemaJson { get; set; } // Dynamic form fields for Angular
    public bool IsActive { get; set; } = true;
}

public class Submission : ITenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid TemplateId { get; set; }
    public required string CreatedByUserId { get; set; }
    public string? CreatedByEmail { get; set; }
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Draft;
    public required string PayloadJson { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public WorkflowTemplate Template { get; set; } = null!;
}

public class AuditEvent : ITenantEntity
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public required string EntityType { get; set; }
    public required string EntityId { get; set; }
    public required string Action { get; set; }     // Created, Transitioned, Viewed
    public required string ActorUserId { get; set; }
    public string? SummaryJson { get; set; }        // Redacted before/after
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
}