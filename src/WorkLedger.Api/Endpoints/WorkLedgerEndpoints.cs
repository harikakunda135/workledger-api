using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkLedger.Core;
using WorkLedger.Core.Entities;
using WorkLedger.Infrastructure;

namespace WorkLedger.Api.Endpoints;

public static class WorkLedgerEndpoints
{
    public static IEndpointRouteBuilder MapWorkLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapTenantEndpoints();
        app.MapTemplateEndpoints();
        app.MapSubmissionEndpoints();
        return app;
    }

    private static void MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tenants").WithTags("Tenants");

        group.MapGet("/", async (WorkflowDbContext db, CancellationToken ct) =>
        {
            var tenants = await db.Tenants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .Select(t => new TenantResponse(t.Id, t.Name, t.Slug, t.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(tenants);
        });

        group.MapPost("/", async (CreateTenantRequest req, WorkflowDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Slug))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["name/slug"] = ["Name and slug are required."]
                });
            }

            if (req.Name.Trim().Length > 200 || req.Slug.Trim().Length > 100)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["name/slug"] = ["Name must be 200 characters or fewer and slug 100 characters or fewer."]
                });
            }

            var slug = req.Slug.Trim().ToLowerInvariant();
            var exists = await db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Slug == slug, ct);
            if (exists)
            {
                return Results.Problem(
                    title: "Tenant slug conflict",
                    detail: $"A tenant with slug '{slug}' already exists.",
                    statusCode: StatusCodes.Status409Conflict,
                    type: "https://workledger.local/problems/tenant-slug-conflict");
            }

            var tenant = new Tenant { Name = req.Name.Trim(), Slug = slug };
            db.Tenants.Add(tenant);

            db.AuditEvents.Add(new AuditEvent
            {
                TenantId = tenant.Id,
                EntityType = nameof(Tenant),
                EntityId = tenant.Id.ToString(),
                Action = "Created",
                ActorUserId = "system",
                SummaryJson = JsonSerializer.Serialize(new { tenant.Name, tenant.Slug })
            });

            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/tenants/{tenant.Id}",
                new TenantResponse(tenant.Id, tenant.Name, tenant.Slug, tenant.CreatedAt));
        });
    }

    private static void MapTemplateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/templates").WithTags("Templates");

        group.MapGet("/", async (WorkflowDbContext db, CancellationToken ct) =>
        {
            var items = await db.Templates
                .AsNoTracking()
                .OrderBy(t => t.Code)
                .Select(t => new TemplateResponse(t.Id, t.TenantId, t.Code, t.Name, t.SchemaJson, t.IsActive))
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapPost("/", async (
            CreateTemplateRequest req,
            ITenantContext tenantContext,
            WorkflowDbContext db,
            CancellationToken ct) =>
        {
            if (tenantContext.TenantId == Guid.Empty)
                return Results.BadRequest(new { error = "Missing or invalid X-Tenant-Id header." });

            if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)
                || string.IsNullOrWhiteSpace(req.SchemaJson))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["code/name/schemaJson"] = ["Code, name, and schemaJson are required."]
                });
            }

            if (!IsValidJson(req.SchemaJson))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["schemaJson"] = ["SchemaJson must be valid JSON."]
                });
            }

            var code = req.Code.Trim().ToUpperInvariant();
            var duplicate = await db.Templates.AnyAsync(t => t.Code == code, ct);
            if (duplicate)
            {
                return Results.Problem(
                    title: "Duplicate template code",
                    detail: $"Template code '{code}' already exists for this tenant.",
                    statusCode: StatusCodes.Status409Conflict,
                    type: "https://workledger.local/problems/duplicate-template-code");
            }

            var template = new WorkflowTemplate
            {
                TenantId = tenantContext.TenantId,
                Code = code,
                Name = req.Name.Trim(),
                SchemaJson = req.SchemaJson,
                IsActive = req.IsActive
            };

            db.Templates.Add(template);
            db.AuditEvents.Add(new AuditEvent
            {
                TenantId = template.TenantId,
                EntityType = nameof(WorkflowTemplate),
                EntityId = template.Id.ToString(),
                Action = "Created",
                ActorUserId = "system",
                SummaryJson = JsonSerializer.Serialize(new { template.Code, template.IsActive })
            });

            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/templates/{template.Id}",
                new TemplateResponse(template.Id, template.TenantId, template.Code, template.Name, template.SchemaJson, template.IsActive));
        });
    }

    private static void MapSubmissionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/submissions").WithTags("Submissions");

        group.MapGet("/", async (SubmissionStatus? status, WorkflowDbContext db, CancellationToken ct) =>
        {
            var query = db.Submissions.AsNoTracking().AsQueryable();
            if (status.HasValue)
                query = query.Where(s => s.Status == status.Value);

            var items = await query
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => ToResponse(s))
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapGet("/{id:guid}", async (Guid id, WorkflowDbContext db, CancellationToken ct) =>
        {
            var submission = await db.Submissions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
            return submission is null ? Results.NotFound() : Results.Ok(ToResponse(submission));
        });

        group.MapGet("/{id:guid}/audit", async (Guid id, WorkflowDbContext db, CancellationToken ct) =>
        {
            var idStr = id.ToString();
            var events = await db.AuditEvents
                .AsNoTracking()
                .Where(e => e.EntityType == nameof(Submission) && e.EntityId == idStr)
                .OrderByDescending(e => e.OccurredAt)
                .Select(e => new AuditEventResponse(
                    e.Id, e.TenantId, e.EntityType, e.EntityId, e.Action, e.ActorUserId, e.SummaryJson, e.OccurredAt))
                .ToListAsync(ct);

            return Results.Ok(events);
        });

        group.MapPost("/", async (
            HttpRequest httpRequest,
            CreateSubmissionRequest req,
            ITenantContext tenantContext,
            WorkflowDbContext db,
            CancellationToken ct) =>
        {
            if (tenantContext.TenantId == Guid.Empty)
                return Results.BadRequest(new { error = "Missing or invalid X-Tenant-Id header." });

            if (string.IsNullOrWhiteSpace(req.CreatedByUserId)
                || string.IsNullOrWhiteSpace(req.PayloadJson)
                || !IsValidJson(req.PayloadJson))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["createdByUserId/payloadJson"] =
                        ["CreatedByUserId is required and payloadJson must be valid JSON."]
                });
            }

            if (req.CreatedByUserId.Trim().Length > 200)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["createdByUserId"] = ["CreatedByUserId must be 200 characters or fewer."]
                });
            }

            var idempotencyKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                var existing = await db.Submissions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.IdempotencyKey == idempotencyKey, ct);

                if (existing is not null)
                    return Results.Ok(ToResponse(existing));
            }

            var templateExists = await db.Templates.AnyAsync(t => t.Id == req.TemplateId && t.IsActive, ct);
            if (!templateExists)
            {
                return Results.Problem(
                    title: "Template unavailable",
                    detail: $"Active template '{req.TemplateId}' was not found for this tenant.",
                    statusCode: StatusCodes.Status409Conflict,
                    type: "https://workledger.local/problems/template-unavailable");
            }

            var submission = new Submission
            {
                TenantId = tenantContext.TenantId,
                TemplateId = req.TemplateId,
                CreatedByUserId = req.CreatedByUserId.Trim(),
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
                SummaryJson = JsonSerializer.Serialize(new { submission.TemplateId, Status = submission.Status.ToString() })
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
                    return Results.Ok(ToResponse(raced));

                throw;
            }

            return Results.Created($"/api/submissions/{submission.Id}", ToResponse(submission));
        });

        group.MapPost("/{id:guid}/transition", async (
            Guid id,
            TransitionSubmissionRequest req,
            WorkflowDbContext db,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.ActorUserId))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["actorUserId"] = ["ActorUserId is required."]
                });
            }

            var submission = await db.Submissions.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (submission is null)
                return Results.NotFound();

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
                ActorUserId = req.ActorUserId.Trim(),
                SummaryJson = JsonSerializer.Serialize(new
                {
                    From = previousStatus.ToString(),
                    To = req.TargetStatus.ToString(),
                    req.Reason
                })
            });

            await db.SaveChangesAsync(ct);
            return Results.Ok(ToResponse(submission));
        });
    }

    private static bool IsValidJson(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static SubmissionResponse ToResponse(Submission s) => new(
        s.Id,
        s.TenantId,
        s.TemplateId,
        s.CreatedByUserId,
        s.Status,
        s.PayloadJson,
        s.IdempotencyKey,
        s.CreatedAt,
        s.UpdatedAt);
}