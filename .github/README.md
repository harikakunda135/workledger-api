# WorkLedger API

A reusable, domain-agnostic **Multi-Tenant Workflow & Compliance Portal** backend built as a low-cost, high-signal starter for technical interviews, architecture walkthroughs, and take-home exercises.

## Why This Project Exists
- **Fast domain pivoting without rewrites:** Models core enterprise workflows around generic `Tenants`, `WorkflowTemplates` (JSON-schema-driven), `Submissions` (state-machine-controlled), and append-only `AuditEvents` so it adapts quickly to different industries.
- **One repo, one shared cloud setup, many interviews:** Uses `main` as a clean baseline and `demo/<company>` branches for each interview. The default and interview deployments share an App Service Plan and SQL server but use separate apps, databases, and Terraform state; the pipeline provisions interview resources without duplicating shared infrastructure.
- **Generic database for flexible schemas:** The Azure SQL database uses a domain-neutral name (`WorkLedgerDb` / `sqldb-workledger-dev`). Add new tables, columns, EF Core migrations, and interviewer-specific seed data on each `demo/*` branch as needed.
- **Interview-ready correctness out of the box:** Tenant isolation via EF Core global query filters (`ITenantEntity`), idempotent writes (`Idempotency-Key`), explicit state-transition guards, `409 Conflict` `ProblemDetails` responses, and append-only auditability.
- **Zero local DB / Docker dependency:** Targets Azure SQL and Azure App Service directly via Terraform (`azurerm` ~> 5.0) and Azure DevOps pipelines.
- **Credit-conscious AI workflow:** Pairs a lean `.github/copilot-instructions.md` and `BACKEND_COPILOT_HANDOFF.md` with manual CLI execution to stay well inside a GitHub Copilot Pro budget.

## Target Companies & Domain-Pivot Examples
The same core entities map cleanly to common interview domains via config, labels, `SchemaJson`, and optional new tables:

| Target Company / Domain | `Tenant` | `WorkflowTemplate` | `Submission` | Sample Extra Tables / Features |
| :--- | :--- | :--- | :--- | :--- |
| **Paylocity** (HR / Payroll) | Employer / Organization | Benefits Plan / Time-Off Policy | Enrollment / Change Request | Employees, Dependents, PayPeriods |
| **KPA / Vera** (EHS & Compliance) | Facility / Site | Safety Checklist / Inspection Form | Inspection Report / Incident | CorrectiveActions, Attachments |
| **Guild Mortgage** (Lending) | Branch / Loan Team | Loan Product / Underwriting Checklist | Loan Application / Milestone | Borrowers, Documents, Conditions |
| **Lumicera Health** (Healthcare) | Clinic / Pharmacy | Intake Form / Prior-Auth Template | Patient Intake / Auth Request | Prescriptions, InsurancePlans |
| **Payabli** (Payments / Fintech) | Merchant / Partner | KYB Onboarding Tier / Risk Checklist | Onboarding / Dispute Case | BankAccounts, PayoutRules |

## Single-Repo Branching & DB Reset Workflow
- **`main` (Clean Base):** Holds the untouched starter solution, base `InitialCreate` migration, Terraform baseline, and Azure DevOps YAML. Never commit interview-specific tables or seed data directly to `main`.
- **`demo/<company>` (Active Interview):** Create a branch from `main` (e.g., `git checkout -b demo/paylocity` or `demo/guild-mortgage`). Add domain-specific entities, a clearly named EF Core migration (`dotnet ef migrations add <DomainChange>`), and seed data matching the interviewer's prompt.
- **Keeping the default demo stable:** `main` deploys to `app-<prefix>-api-<env>` and its own database. `demo/*` deploys to `app-<prefix>-api-interview` and a separate interview database on the same App Service Plan and SQL server, so interview migrations do not alter the default database.
- **Interview environment lifecycle:** The first `demo/*` run creates the interview app and database in a separate Terraform state. To remove only those resources after an interview, manually run the pipeline for a `demo/*` branch with the `destroyInterview` parameter enabled. Before switching to a different interview branch, destroy and recreate the interview environment to avoid schema drift.
- **Pipeline behavior:** Pushing to `main` or `demo/*` triggers build, test, and migration-bundle generation. Terraform on `main` manages the default stack; Terraform on `demo/*` manages only the interview app/database and references the shared plan and SQL server. The interview app shares the B1 plan's capacity with the default app. Its Basic database is an additional billable resource while it exists. Restrict who can push to demo branches.

## Architecture Snapshot
- **Solution (`WorkLedger.slnx`):**
  - `src/WorkLedger.Core` — Entities, contracts, state machine, and domain exceptions.
  - `src/WorkLedger.Infrastructure` — `WorkflowDbContext`, global query filters, design-time factory, and EF Core migrations.
  - `src/WorkLedger.Api` — Minimal APIs, `X-Tenant-Id` context resolution, `ProblemDetails`, and `WorkLedgerExceptionHandler`.
  - `tests/WorkLedger.Tests` — Focused unit/contract tests for CI signal.
- **Planned Cloud & CI/CD:**
  - `infra/` — Terraform (`azurerm` ~> 5.0) for the shared Linux App Service Plan and SQL server, plus separate default and interview apps/databases.
  - `pipelines/azure-pipelines.yml` — Build, test, EF migration bundle generation, isolated Terraform state for the interview stack, and branch-targeted deployment.

## Scope & Tradeoffs
- **Header-based tenant context (`X-Tenant-Id`)** is a placeholder for local/demo verification and should be replaced by JWT/Entra ID claims in production.
- **Low-cost SKUs** are favored for short-lived evaluation environments; pause or destroy Azure resources between interview cycles if you want zero idle spend.

## Azure DevOps First Run
The pipeline bootstraps Terraform state automatically; no Azure resource needs to be created manually. The first `main` run creates the state resource group, LRS StorageV2 account, and private blob container with Azure CLI so Terraform can initialize its remote backend; Terraform then imports and manages those resources in the bootstrap state before provisioning the default App Service Plan, app, SQL server, and database. Subsequent `main` runs reuse the remote states. A `demo/*` run uses a separate Terraform state to create the interview app and database on the shared plan and SQL server. Set the pipeline's `destroyInterview` parameter on a manual `demo/*` run to destroy only the interview app and database.

Create an Azure Resource Manager service connection in Azure DevOps using Workload Identity Federation and grant it Contributor access to the subscription. The pipeline uses that connection to register the `Microsoft.Storage`, `Microsoft.Web`, and `Microsoft.Sql` resource providers, create resources, and retrieve the storage account key for Terraform's remote backend. Limit access to the service connection and state storage because Terraform state includes sensitive values.

Create a Library variable group named `workledger-demo` with these variables before the first run; mark both passwords/connection strings as secret and authorize only this pipeline to use the group:

| Variable | Value |
| --- | --- |
| `AZURE_SERVICE_CONNECTION` | Service connection display name |
| `TF_PREFIX` | Globally unique short lowercase prefix for resource names |
| `TF_ENV` | Environment name, such as `dev` |
| `TF_LOCATION` | Azure region, such as `centralus` |
| `TF_STATE_STORAGE_ACCOUNT` | Globally unique 3-24 character lowercase alphanumeric name |
| `SQL_ADMIN_LOGIN` | Azure SQL administrator login |
| `SQL_ADMIN_PASSWORD` | Azure SQL administrator password |
| `SQL_CONNECTION_STRING` | Secret connection string for the default database `sqldb-<prefix>-<env>`; interview migrations use the SQL admin credentials to target `sqldb-<prefix>-interview` |
| `ALLOWED_ORIGINS` | JSON array of frontend origins, or `[]` for the interview demo |

Run the pipeline on `main` first to create the shared infrastructure. Only then create/push `demo/<company>` branches. The App Service and Basic Azure SQL database are billable while running; destroy or stop resources between interview cycles to control costs.

### Manual Azure Setup and Recovery

Normally, no Azure resources need to be created manually. The pipeline registers the required resource providers and bootstraps the Terraform state account/container before Terraform provisions the App Service and SQL resources.

Before the first run, manually configure:

1. An Azure Resource Manager service connection using Workload Identity Federation, targeting the subscription and tenant used by this pipeline. The Terraform tasks use `workledger-demo-azure-wif-mg`.
2. A `Contributor` role assignment for that service connection's service principal at the target subscription. The principal must be the same identity used by the service connection.
3. The `workledger-demo` variable group and values listed above. Keep passwords and connection strings secret.

The pipeline registers `Microsoft.Storage`, `Microsoft.Web`, and `Microsoft.Sql`. If it cannot register a provider, open **Azure Portal → Subscriptions → Azure subscription 1 → Resource providers**, search for the namespace named in the error, select it, and choose **Register**. Wait until its status is **Registered**, then rerun the pipeline. Terraform errors such as `MissingSubscriptionRegistration` mean the corresponding namespace was not registered on the subscription.

#### App Service plan quota

If Terraform reports `Current Limit (B1 App Service instances): 0`, the subscription has no B1 App Service instance quota in the deployment region. This is an Azure quota restriction, not an OIDC login, role-assignment, or Terraform configuration error; rerunning the pipeline or granting Contributor again will not resolve it.

Check the `TF_LOCATION` value in the `workledger-demo` variable group and request a quota increase for **App Service** in that same region. In the Azure portal, open **Quotas**, choose **App Service**, select the region, then request a limit of at least **1** for **B1 App Service instances**. Wait for approval before rerunning the pipeline. If the error payload leaves `Location` blank, verify that `TF_LOCATION` is set to the intended region before selecting the quota region. If the request is unavailable or denied, choose another region or an appropriate lower plan SKU; changing regions can require replacing deployed resources.

#### Optional state-storage fallback

Only use this if the bootstrap task fails while creating its state storage account. In **Azure Portal → Storage accounts**, create an account using the pipeline's `TF_STATE_STORAGE_ACCOUNT` name and `TF_LOCATION` region, in the resource group `rg-${TF_PREFIX}-tfstate-${TF_ENV}`. Use **StorageV2**, **Standard**, **LRS**, minimum TLS **1.2**, disable anonymous blob access, and leave storage account key access enabled. Enable blob versioning. The pipeline uses the account key for Terraform's remote backend, so do not disable key access.

The container is named `tfstate` and must be private. The pipeline normally creates it automatically; if you create it manually, use **Containers → + Container → Private (no anonymous access)**. On the first successful bootstrap, Terraform imports the existing resource group, storage account, and container into its state. Do not manually create the App Service Plan, App Service, SQL server, or SQL database; Terraform provisions those.