# WorkLedger API

A reusable, domain-agnostic **Multi-Tenant Workflow & Compliance Portal** backend built to serve as a low-cost, high-signal starter for technical interviews, architecture walkthroughs, and take-home exercises.

## Why This Project Exists
- **Fast domain pivoting without rewrites:** Models core enterprise workflows around generic `Tenants`, `WorkflowTemplates` (JSON-schema-driven), `Submissions` (state-machine-controlled), and append-only `AuditEvents` so it can adapt quickly to HR/payroll, safety/compliance, lending, healthcare, or payments scenarios.
- **Interview-ready correctness out of the box:** Demonstrates tenant isolation via EF Core global query filters (`ITenantEntity`), idempotent writes (`Idempotency-Key`), explicit state-transition guards, `409 Conflict` `ProblemDetails` responses, and auditability.
- **Zero local DB / Docker dependency:** Designed to target Azure SQL and Azure App Service directly through Terraform (`azurerm` ~> 5.0) and Azure DevOps pipelines, keeping local workstation setup minimal.
- **Credit-conscious AI workflow:** Pairs a lean `.github/copilot-instructions.md` and handoff docs with manual CLI execution so GitHub Copilot Pro credits go toward high-value logic rather than scaffolding loops.

## Architecture Snapshot
- **Solution (`WorkLedger.slnx`):**
  - `src/WorkLedger.Core` — Entities, contracts, state machine, and domain exceptions.
  - `src/WorkLedger.Infrastructure` — `WorkflowDbContext`, query filters, design-time factory, and EF Core migrations.
  - `src/WorkLedger.Api` — Minimal APIs, `X-Tenant-Id` context resolution, `ProblemDetails`, and `WorkLedgerExceptionHandler`.
  - `tests/WorkLedger.Tests` — Focused unit/contract tests for CI signal.
- **Planned Cloud & CI/CD:**
  - `infra/` — Terraform (`azurerm` ~> 5.0) for App Service (Linux), Azure SQL, and configuration wiring.
  - `pipelines/azure-pipelines.yml` — Build, test, EF migration bundle generation, Terraform plan/apply, and deployment.

## Scope & Tradeoffs
- **Header-based tenant context (`X-Tenant-Id`)** is a placeholder for local/demo verification and should be replaced by JWT/Entra ID claims before production use.
- **Low-cost SKUs** are favored for short-lived evaluation environments; tear down Azure resources after demos to avoid ongoing charges.

## Azure DevOps Terraform State Setup
Create the Terraform state storage before running the pipeline; Terraform cannot create the storage backend it needs to initialize itself.

1. In Azure, create a resource group, a StorageV2 account with public blob access disabled, and a private blob container (for example, `tfstate`).
2. Grant the Azure DevOps service connection identity **Contributor** on the subscription (to provision infrastructure) and **Storage Blob Data Contributor** on the state storage account.
3. Configure these pipeline variables. Mark SQL credentials as secret:

   | Variable | Value |
   | --- | --- |
   | `AZURE_SERVICE_CONNECTION` | Azure Resource Manager service connection name |
   | `TF_STATE_RESOURCE_GROUP` | Resource group containing the state storage account |
   | `TF_STATE_STORAGE_ACCOUNT` | Storage account name |
   | `TF_STATE_CONTAINER` | Private blob container name |
   | `TF_PREFIX` | Globally unique, short application prefix |
   | `TF_ENV` | Environment name, such as `dev` |
   | `TF_LOCATION` | Azure region, such as `centralus` |
   | `SQL_ADMIN_LOGIN` | Azure SQL administrator login |
   | `SQL_ADMIN_PASSWORD` | Azure SQL administrator password |
   | `ALLOWED_ORIGINS` | JSON array, such as `["https://frontend.example.com"]` |
   | `SQL_CONNECTION_STRING` | Connection string for the EF migration bundle |
   | `APP_SERVICE_NAME` | App Service name created by Terraform |

The pipeline initializes the `azurerm` backend using these values and Azure CLI authentication from the service connection. The state blob includes infrastructure metadata and sensitive Terraform values; restrict access to the state account and do not commit state files.