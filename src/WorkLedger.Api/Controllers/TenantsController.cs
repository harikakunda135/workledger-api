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
[Route("api/tenants")]
public sealed class TenantsController(
    WorkflowDbContext db,
    ITenantContext tenantContext) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = WorkLedgerAuthorization.Read)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (tenantContext.TenantId == Guid.Empty)
            return Forbid();

        var tenants = await db.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantContext.TenantId)
            .OrderBy(t => t.Name)
            .Select(t => new TenantResponse(t.Id, t.Name, t.Slug, t.CreatedAt))
            .ToListAsync(ct);

        return Ok(tenants);
    }

    [HttpPost]
    [Authorize(Policy = WorkLedgerAuthorization.Admin)]
    public async Task<IActionResult> Create(CreateTenantRequest req, CancellationToken ct)
    {
        if (tenantContext.TenantId == Guid.Empty)
            return Forbid();

        var actorUserId = EntraClaims.GetActorUserId(User);
        if (string.IsNullOrWhiteSpace(actorUserId))
            return Forbid();

        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Slug))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["name/slug"] = ["Name and slug are required."]
            }));
        }

        if (req.Name.Trim().Length > 200 || req.Slug.Trim().Length > 100)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["name/slug"] = ["Name must be 200 characters or fewer and slug 100 characters or fewer."]
            }));
        }

        var slug = req.Slug.Trim().ToLowerInvariant();
        var exists = await db.Tenants.AnyAsync(
            t => t.Id == tenantContext.TenantId || t.Slug == slug, ct);
        if (exists)
        {
            return Problem(
                title: "Tenant already exists",
                detail: "The authenticated directory already has a tenant record or the slug is in use.",
                statusCode: StatusCodes.Status409Conflict,
                type: "https://workledger.local/problems/tenant-conflict");
        }

        var tenant = new Tenant
        {
            Id = tenantContext.TenantId,
            Name = req.Name.Trim(),
            Slug = slug
        };
        db.Tenants.Add(tenant);

        db.AuditEvents.Add(new AuditEvent
        {
            TenantId = tenant.Id,
            EntityType = nameof(Tenant),
            EntityId = tenant.Id.ToString(),
            Action = "Created",
            ActorUserId = actorUserId,
            SummaryJson = JsonSerializer.Serialize(new { tenant.Name, tenant.Slug })
        });

        await db.SaveChangesAsync(ct);
        return Created($"/api/tenants/{tenant.Id}",
            new TenantResponse(tenant.Id, tenant.Name, tenant.Slug, tenant.CreatedAt));
    }
}
