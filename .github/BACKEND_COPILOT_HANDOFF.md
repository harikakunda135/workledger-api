# WorkLedger Backend — Copilot Cloud & CI/CD Handoff

## Current Baseline (Already Completed)
- Solution: `WorkLedger.slnx` with `src/WorkLedger.Core`, `src/WorkLedger.Infrastructure`, `src/WorkLedger.Api`, and `tests/WorkLedger.Tests`.
- Core & EF: `WorkLedgerEntities.cs`, `WorkflowContracts.cs`, `WorkflowDbContext.cs` (global `TenantId` query filters, idempotency unique index, `AuditEvents`), `WorkflowDbContextFactory.cs`, `InitialCreate` migration.
- API: `Program.cs` (`WorkflowDbContext`, `HeaderTenantContext` via `X-Tenant-Id`, `ProblemDetails`), `WorkLedgerEndpoints.cs` (Tenants, Templates, Submissions, idempotency, transitions, audit log), `Middleware/WorkLedgerExceptionHandler.cs` (`409 Conflict` for invalid transitions & concurrency).

## Target State (No Local DB / No Docker Required)
1. **Cloud-first runtime & migrations**
   - Host API on Azure App Service (Linux, .NET 10) and database on Azure SQL (provisioned via Terraform).
   - Keep `Program.cs` compatible with Azure SQL connection strings from App Settings / Key Vault (`ConnectionStrings__DefaultConnection`) and Azure AD / Managed Identity or SQL auth.
   - Add an idempotent startup/CI migration path (EF SQL script or `efbundle.exe` generated in Azure Pipelines—do **not** rely on local SQL Server/LocalDB).
2. **Security & CORS baseline for split frontend**
   - Configure CORS for the Angular frontend origin(s) via configuration (`Cors__AllowedOrigins__0`, etc.).
   - Add `/healthz` readiness endpoint (checks DB connectivity lightly or returns healthy status cleanly).
   - Ensure `AuditEvent` writes remain append-only and `TenantId` is never trusted from request bodies when `X-Tenant-Id` / auth claim is present.
3. **Terraform (`infra/`) — `azurerm` ~> 5.0**
   - `infra/providers.tf` (pinned `azurerm` ~> 5.0, optional remote state backend block commented for Azure Storage).
   - `infra/variables.tf` (`prefix`, `env`, `location`, `sql_admin_login`, `sql_admin_password` marked sensitive, `allowed_origins`).
   - `infra/main.tf`:
     - Resource Group
     - App Service Plan (`B1` Linux) + Linux Web App (`dotnet_version = "10.0"`, `always_on = false`, HTTPS only)
     - Azure SQL Server + Serverless/Basic Database (`GP_S_Gen5` or `Basic` for minimal cost; firewall rule allowing Azure services)
     - Wire `ConnectionStrings__DefaultConnection` (or Key Vault reference) into the Web App.
   - `infra/outputs.tf` (API URL, SQL FQDN, RG name).
4. **Azure DevOps CI/CD (`pipelines/azure-pipelines.yml`)**
   - Stage 1 (`BuildAndTest`): `dotnet restore`, `dotnet build -c Release --no-restore`, `dotnet test -c Release --no-build`, publish API artifact, generate EF Core migration bundle (`dotnet ef migrations bundle --self-contained -r linux-x64`).
   - Stage 2 (`InfraPlanApply`): `terraform init`, `terraform validate`, `terraform plan -out=tfplan` (and gated `apply` on `main` / manual approval environment).
   - Stage 3 (`DeployApi`): Run EF migration bundle against Azure SQL (or parameterized connection string from Variable Group/Service Connection) + `AzureWebApp@1` / zip deploy to Azure App Service.
5. **Minimal Tests (`tests/WorkLedger.Tests`)**
   - Add focused unit tests for `SubmissionStateMachine` (valid/invalid transitions) and `WorkLedgerExceptionHandler` (`409` `ProblemDetails` mapping) so CI has real signal without spinning up SQL.

## Copilot Execution Rules (Credit-Saving)
- Edit **only** the files listed above; do not refactor existing entities, contracts, or endpoints unless required to compile.
- Ask before creating extra helper layers or abstractions.
- Do not run shell loops in Agent Mode; output exact file diffs/contents so I can apply and run `az` / `terraform` / `dotnet` manually.
- Keep responses concise; omit explanatory essays.