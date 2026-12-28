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
[Route("api/templates")]
public sealed class TemplatesController(
    WorkflowDbContext db,
    ITenantContext tenantContext) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = WorkLedgerAuthorization.Read)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var items = await db.Templates
            .AsNoTracking()
            .OrderBy(t => t.Code)
            .Select(t => new TemplateResponse(t.Id, t.TenantId, t.Code, t.Name, t.SchemaJson, t.IsActive))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost]
    [Authorize(Policy = WorkLedgerAuthorization.Write)]
    public async Task<IActionResult> Create(CreateTemplateRequest req, CancellationToken ct)
    {
        if (tenantContext.TenantId == Guid.Empty)
            return Forbid();

        var actorUserId = EntraClaims.GetActorUserId(User);
        if (string.IsNullOrWhiteSpace(actorUserId))
            return Forbid();

        if (string.IsNullOrWhiteSpace(req.Code)
            || string.IsNullOrWhiteSpace(req.Name)
            || string.IsNullOrWhiteSpace(req.SchemaJson))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["code/name/schemaJson"] = ["Code, name, and schemaJson are required."]
            }));
        }

        var schemaErrors = JsonSchemaValidator.ValidateSchema(req.SchemaJson);
        if (schemaErrors.Count > 0)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["schemaJson"] = schemaErrors.ToArray()
            }));
        }

        var code = req.Code.Trim().ToUpperInvariant();
        var duplicate = await db.Templates.AnyAsync(t => t.Code == code, ct);
        if (duplicate)
        {
            return Problem(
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
            ActorUserId = actorUserId,
            SummaryJson = JsonSerializer.Serialize(new { template.Code, template.IsActive })
        });

        await db.SaveChangesAsync(ct);
        return Created($"/api/templates/{template.Id}",
            new TemplateResponse(template.Id, template.TenantId, template.Code, template.Name,
                template.SchemaJson, template.IsActive));
    }
}
