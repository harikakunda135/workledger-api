using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using WorkLedger.Core.Entities;

namespace WorkLedger.Infrastructure;

public sealed class WorkflowDbContextFactory : IDesignTimeDbContextFactory<WorkflowDbContext>
{
    public WorkflowDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<WorkflowDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=tcp:placeholder.database.windows.net,1433;Initial Catalog=WorkLedgerDb;User ID=placeholder;Password=placeholder;Encrypt=True;TrustServerCertificate=False;";

        optionsBuilder.UseSqlServer(
            connectionString);

        return new WorkflowDbContext(optionsBuilder.Options, new DesignTimeTenantContext());
    }

    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public Guid TenantId => Guid.Empty;
    }
}