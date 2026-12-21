# WorkLedger API

A reusable, domain-agnostic **Multi-Tenant Workflow & Compliance Portal** backend built as a low-cost, high-signal starter for technical interviews, architecture walkthroughs, and take-home exercises.

## Why This Project Exists
- **Fast domain pivoting without rewrites:** Models core enterprise workflows around generic `Tenants`, `WorkflowTemplates` (JSON-schema-driven), `Submissions` (state-machine-controlled), and append-only `AuditEvents` so it adapts quickly to different industries.
- **One repo, one cloud setup, many interviews:** Uses `main` as a clean, frozen baseline and `demo/<company>` branches for each interview. Because Azure App Service, Azure SQL, Terraform state, and Azure DevOps CI/CD stay wired to this single repo, each new take-home only requires code, migration, and seed changes—no redoing pipelines or reprovisioning cloud resources.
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
- **Avoiding schema drift on shared Azure SQL:** Because EF Core migrations are cumulative and not branch-aware, reset/recreate `sqldb-workledger-dev` (or run a quick cleanup script) before switching to a different `demo/*` branch so old interview tables don't linger.
- **Pipeline behavior:** Pushing to `main` or `demo/*` triggers the same Azure DevOps pipeline to build, test, and generate the EF migration bundle. Terraform plan/apply runs only on `main`; both `main` and `demo/*` deploy to the same App Service and Azure SQL database. Reset the shared database before switching between interview branches to avoid schema drift. Protect the shared deployment environment with approvals if branch deployments should be reviewed.

## Architecture Snapshot
- **Solution (`WorkLedger.slnx`):**
  - `src/WorkLedger.Core` — Entities, contracts, state machine, and domain exceptions.
  - `src/WorkLedger.Infrastructure` — `WorkflowDbContext`, global query filters, design-time factory, and EF Core migrations.
  - `src/WorkLedger.Api` — Minimal APIs, `X-Tenant-Id` context resolution, `ProblemDetails`, and `WorkLedgerExceptionHandler`.
  - `tests/WorkLedger.Tests` — Focused unit/contract tests for CI signal.
- **Planned Cloud & CI/CD:**
  - `infra/` — Terraform (`azurerm` ~> 5.0) for App Service (Linux), Azure SQL (`sqldb-workledger-dev`), and configuration wiring.
  - `pipelines/azure-pipelines.yml` — Build, test, EF migration bundle generation, Terraform plan/apply, and deployment.

## Scope & Tradeoffs
- **Header-based tenant context (`X-Tenant-Id`)** is a placeholder for local/demo verification and should be replaced by JWT/Entra ID claims in production.
- **Low-cost SKUs** are favored for short-lived evaluation environments; pause or destroy Azure resources between interview cycles if you want zero idle spend.