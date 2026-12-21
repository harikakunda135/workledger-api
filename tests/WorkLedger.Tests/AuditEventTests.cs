using Microsoft.EntityFrameworkCore;
using WorkLedger.Core.Entities;
using WorkLedger.Infrastructure;

namespace WorkLedger.Tests;

public class AuditEventTests
{
    [Fact]
    public void AuditEventsCannotBeModified()
    {
        var options = new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlServer("Server=tcp:placeholder.database.windows.net,1433;Initial Catalog=WorkLedgerDb;User ID=placeholder;Password=placeholder;Encrypt=True;TrustServerCertificate=False;")
            .Options;
        using var db = new WorkflowDbContext(options, new TestTenantContext());
        var audit = new AuditEvent
        {
            Id = 1,
            TenantId = Guid.NewGuid(),
            EntityType = "Submission",
            EntityId = Guid.NewGuid().ToString(),
            Action = "Created",
            ActorUserId = "test"
        };

        db.AuditEvents.Attach(audit);
        audit.Action = "Changed";
        db.Entry(audit).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    private sealed class TestTenantContext : ITenantContext
    {
        public Guid TenantId { get; } = Guid.Parse("11111111-1111-1111-1111-111111111111");
    }
}
