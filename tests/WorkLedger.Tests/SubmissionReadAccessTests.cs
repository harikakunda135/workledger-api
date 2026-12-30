using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkLedger.Api.Authentication;
using WorkLedger.Api.Controllers;
using WorkLedger.Core;
using WorkLedger.Core.Entities;
using WorkLedger.Infrastructure;

namespace WorkLedger.Tests;

public class SubmissionReadAccessTests
{
    [Theory]
    [InlineData(WorkLedgerRoles.Reader)]
    [InlineData(WorkLedgerRoles.Writer)]
    public async Task ReadersAndWritersSeeOnlyTheirOwnSubmissionsAndAudit(string role)
    {
        var (db, tenant, own, other, crossTenant) = await CreateDataAsync();
        await using (db)
        {
            var controller = CreateController(db, tenant, role);
            var list = Assert.IsType<OkObjectResult>(await controller.Get(null, CancellationToken.None));
            var submissions = Assert.IsAssignableFrom<IEnumerable<SubmissionResponse>>(list.Value);
            Assert.Equal(own.Id, Assert.Single(submissions).Id);
            Assert.IsType<OkObjectResult>(await controller.GetById(own.Id, CancellationToken.None));
            Assert.IsType<OkObjectResult>(await controller.GetAudit(own.Id, CancellationToken.None));
            Assert.IsType<NotFoundResult>(await controller.GetById(other.Id, CancellationToken.None));
            Assert.IsType<NotFoundResult>(await controller.GetAudit(other.Id, CancellationToken.None));
            Assert.IsType<NotFoundResult>(await controller.GetById(crossTenant.Id, CancellationToken.None));
        }
    }

    [Theory]
    [InlineData(WorkLedgerRoles.Reviewer)]
    [InlineData(WorkLedgerRoles.Admin)]
    public async Task ReviewersAndAdminsSeeTheirTenantButNotAnotherTenant(string role)
    {
        var (db, tenant, own, other, crossTenant) = await CreateDataAsync();
        await using (db)
        {
            var controller = CreateController(db, tenant, role);
            var list = Assert.IsType<OkObjectResult>(await controller.Get(null, CancellationToken.None));
            var submissions = Assert.IsAssignableFrom<IEnumerable<SubmissionResponse>>(list.Value);
            Assert.Equal(2, submissions.Count());
            Assert.Contains(submissions, item => item.Id == own.Id);
            Assert.Contains(submissions, item => item.Id == other.Id);
            Assert.IsType<OkObjectResult>(await controller.GetAudit(other.Id, CancellationToken.None));
            Assert.IsType<NotFoundResult>(await controller.GetById(crossTenant.Id, CancellationToken.None));
            Assert.IsType<NotFoundResult>(await controller.GetAudit(crossTenant.Id, CancellationToken.None));
        }
    }

    [Fact]
    public async Task MissingActorAndReusedKeyDoNotExposeAnotherSubmission()
    {
        var (db, tenant, _, other, _) = await CreateDataAsync();
        await using (db)
        {
            var missingActor = CreateController(db, tenant, WorkLedgerRoles.Admin, null);
            Assert.IsType<ForbidResult>(await missingActor.Get(null, CancellationToken.None));
            Assert.IsType<ForbidResult>(await missingActor.GetById(other.Id, CancellationToken.None));
            Assert.IsType<ForbidResult>(await missingActor.GetAudit(other.Id, CancellationToken.None));

            var writer = CreateController(db, tenant, WorkLedgerRoles.Writer);
            writer.Request.Headers["Idempotency-Key"] = " other-key ";
            var result = await writer.Create(new CreateSubmissionRequest(other.TemplateId, "{}"), CancellationToken.None);
            Assert.IsType<ConflictObjectResult>(result);
        }
    }

    private static async Task<(WorkflowDbContext Db, TestTenantContext Tenant, Submission Own, Submission Other, Submission CrossTenant)>
        CreateDataAsync()
    {
        var tenant = new TestTenantContext();
        var options = new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new WorkflowDbContext(options, tenant);
        var templateId = Guid.NewGuid();
        var own = new Submission { TenantId = tenant.TenantId, TemplateId = templateId, CreatedByUserId = "owner", PayloadJson = "{}" };
        var other = new Submission { TenantId = tenant.TenantId, TemplateId = templateId, CreatedByUserId = "other", PayloadJson = "{}", IdempotencyKey = "other-key" };
        var crossTenant = new Submission { TenantId = Guid.NewGuid(), TemplateId = templateId, CreatedByUserId = "owner", PayloadJson = "{}" };
        db.Submissions.AddRange(own, other, crossTenant);
        db.AuditEvents.AddRange(new[] { own, other, crossTenant }.Select(submission => new AuditEvent
        {
            TenantId = submission.TenantId,
            EntityType = nameof(Submission),
            EntityId = submission.Id.ToString(),
            Action = "Created",
            ActorUserId = submission.CreatedByUserId
        }));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return (db, tenant, own, other, crossTenant);
    }

    private static SubmissionsController CreateController(
        WorkflowDbContext db, TestTenantContext tenant, string role, string? actor = "owner")
    {
        var claims = new List<Claim> { new("roles", role) };
        if (actor is not null)
            claims.Add(new Claim("oid", actor));
        return new SubmissionsController(db, tenant)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer", "name", "roles"))
                }
            }
        };
    }

    private sealed class TestTenantContext : ITenantContext
    {
        public Guid TenantId { get; } = Guid.NewGuid();
    }
}
