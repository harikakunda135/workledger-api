using WorkLedger.Core.Entities;

namespace WorkLedger.Core;

public sealed record CreateTenantRequest(string Name, string Slug);
public sealed record TenantResponse(Guid Id, string Name, string Slug, DateTimeOffset CreatedAt);

public sealed record CreateTemplateRequest(string Code, string Name, string SchemaJson, bool IsActive = true);
public sealed record TemplateResponse(Guid Id, Guid TenantId, string Code, string Name, string SchemaJson, bool IsActive);

public sealed record CreateSubmissionRequest(Guid TemplateId, string CreatedByUserId, string PayloadJson);
public sealed record TransitionSubmissionRequest(SubmissionStatus TargetStatus, string ActorUserId, string? Reason = null);
public sealed record SubmissionResponse(
    Guid Id,
    Guid TenantId,
    Guid TemplateId,
    string CreatedByUserId,
    SubmissionStatus Status,
    string PayloadJson,
    string? IdempotencyKey,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record AuditEventResponse(
    long Id,
    Guid TenantId,
    string EntityType,
    string EntityId,
    string Action,
    string ActorUserId,
    string? SummaryJson,
    DateTimeOffset OccurredAt);

public sealed class InvalidStateTransitionException(SubmissionStatus current, SubmissionStatus target)
    : Exception($"Cannot transition submission from '{current}' to '{target}'.")
{
    public SubmissionStatus Current { get; } = current;
    public SubmissionStatus Target { get; } = target;
}

public static class SubmissionStateMachine
{
    private static readonly Dictionary<SubmissionStatus, HashSet<SubmissionStatus>> AllowedTransitions = new()
    {
        [SubmissionStatus.Draft] = [SubmissionStatus.Submitted],
        [SubmissionStatus.Submitted] = [SubmissionStatus.InReview, SubmissionStatus.Rejected],
        [SubmissionStatus.InReview] = [SubmissionStatus.Approved, SubmissionStatus.Rejected],
        [SubmissionStatus.Approved] = [],
        [SubmissionStatus.Rejected] = [SubmissionStatus.Draft]
    };

    public static bool CanTransition(SubmissionStatus current, SubmissionStatus target) =>
        current != target &&
        AllowedTransitions.TryGetValue(current, out var allowed) &&
        allowed.Contains(target);

    public static void EnsureValidTransition(SubmissionStatus current, SubmissionStatus target)
    {
        if (!CanTransition(current, target))
            throw new InvalidStateTransitionException(current, target);
    }
}