using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkLedger.Api.Authentication;
using WorkLedger.Core;
using WorkLedger.Core.Entities;
using WorkLedger.Infrastructure;

namespace WorkLedger.Api.Controllers;

[ApiController]
[Route("api/submissions")]
public sealed class SubmissionsController(
    WorkflowDbContext db,
    ITenantContext tenantContext) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = WorkLedgerAuthorization.Read)]
    public async Task<IActionResult> Get([FromQuery] SubmissionStatus? status, CancellationToken ct)
    {
        var query = db.Submissions.AsNoTracking().AsQueryable();
        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);

        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => ToResponse(s))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = WorkLedgerAuthorization.Read)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var submission = await db.Submissions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, ct);
        return submission is null ? NotFound() : Ok(ToResponse(submission));
    }

    [HttpGet("{id:guid}/audit")]
    [Authorize(Policy = WorkLedgerAuthorization.Read)]
    public async Task<IActionResult> GetAudit(Guid id, CancellationToken ct)
    {
        var idStr = id.ToString();
        var events = await db.AuditEvents
            .AsNoTracking()
            .Where(e => e.EntityType == nameof(Submission) && e.EntityId == idStr)
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => new AuditEventResponse(
                e.Id, e.TenantId, e.EntityType, e.EntityId, e.Action, e.ActorUserId, e.SummaryJson, e.OccurredAt))
            .ToListAsync(ct);

        return Ok(events);
    }

    [HttpPost]
    [Authorize(Policy = WorkLedgerAuthorization.Write)]
    public async Task<IActionResult> Create(CreateSubmissionRequest req, CancellationToken ct)
    {
        if (tenantContext.TenantId == Guid.Empty)
            return Forbid();

        var actorUserId = EntraClaims.GetActorUserId(User);
        if (string.IsNullOrWhiteSpace(actorUserId))
            return Forbid();

        if (string.IsNullOrWhiteSpace(req.PayloadJson)
            || !JsonRequestValidator.IsValid(req.PayloadJson))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["payloadJson"] = ["PayloadJson is required and must be valid JSON."]
            }));
        }

        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await db.Submissions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IdempotencyKey == idempotencyKey, ct);

            if (existing is not null)
                return Ok(ToResponse(existing));
        }

        var templateExists = await db.Templates.AnyAsync(
            t => t.Id == req.TemplateId && t.IsActive, ct);
        if (!templateExists)
        {
            return Problem(
                title: "Template unavailable",
                detail: $"Active template '{req.TemplateId}' was not found for this tenant.",
                statusCode: StatusCodes.Status409Conflict,
                type: "https://workledger.local/problems/template-unavailable");
        }

        var submission = new Submission
        {
            TenantId = tenantContext.TenantId,
            TemplateId = req.TemplateId,
            CreatedByUserId = actorUserId,
            CreatedByEmail = EntraClaims.GetActorUserEmail(User),
            PayloadJson = req.PayloadJson,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            Status = SubmissionStatus.Draft
        };

        db.Submissions.Add(submission);
        db.AuditEvents.Add(new AuditEvent
        {
            TenantId = submission.TenantId,
            EntityType = nameof(Submission),
            EntityId = submission.Id.ToString(),
            Action = "Created",
            ActorUserId = submission.CreatedByUserId,
            SummaryJson = JsonSerializer.Serialize(new
            {
                submission.TemplateId,
                Status = submission.Status.ToString()
            })
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (submission.IdempotencyKey is not null)
        {
            var raced = await db.Submissions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IdempotencyKey == submission.IdempotencyKey, ct);

            if (raced is not null)
                return Ok(ToResponse(raced));

            throw;
        }

        return Created($"/api/submissions/{submission.Id}", ToResponse(submission));
    }

    [HttpPost("{id:guid}/transition")]
    [Authorize(Policy = WorkLedgerAuthorization.Transition)]
    public async Task<IActionResult> Transition(
        Guid id,
        TransitionSubmissionRequest req,
        CancellationToken ct)
    {
        var actorUserId = EntraClaims.GetActorUserId(User);
        if (string.IsNullOrWhiteSpace(actorUserId))
            return Forbid();

        var submission = await db.Submissions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (submission is null)
            return NotFound();

        var previousStatus = submission.Status;
        SubmissionStateMachine.EnsureValidTransition(previousStatus, req.TargetStatus);

        submission.Status = req.TargetStatus;
        submission.UpdatedAt = DateTimeOffset.UtcNow;

        db.AuditEvents.Add(new AuditEvent
        {
            TenantId = submission.TenantId,
            EntityType = nameof(Submission),
            EntityId = submission.Id.ToString(),
            Action = "Transitioned",
            ActorUserId = actorUserId,
            SummaryJson = JsonSerializer.Serialize(new
            {
                From = previousStatus.ToString(),
                To = req.TargetStatus.ToString(),
                req.Reason
            })
        });

        await db.SaveChangesAsync(ct);
        return Ok(ToResponse(submission));
    }

    private static SubmissionResponse ToResponse(Submission submission) => new(
        submission.Id,
        submission.TenantId,
        submission.TemplateId,
        submission.CreatedByUserId,
        submission.CreatedByEmail,
        submission.Status,
        submission.PayloadJson,
        submission.IdempotencyKey,
        submission.CreatedAt,
        submission.UpdatedAt);
}
