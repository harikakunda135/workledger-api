# WorkLedger API

WorkLedger is a .NET API for tenant-scoped workflow templates, submissions,
reviews, and audit history. It provides the live backend for the FlowLedger
Angular application.

## Features

- Microsoft Entra ID authentication and role-based authorization
- Tenant-scoped templates, submissions, and audit events
- Dynamic submission payload validation and workflow state transitions
- Draft creation, review decisions, and an append-only activity history
- Idempotency keys for submission creation and concurrency conflict responses

Template creation validates a subset of JSON Schema: a non-empty `properties`
object with string, number, integer, boolean, or array fields and an optional
`required` array. Supported constraints are `minimum`/`maximum`,
`minLength`/`maxLength`, string `enum` and `format` (`email`, `date`, or
`date-time`), and array `minItems` and string-typed `items`. Other validation
keywords and field types are rejected.

The legacy `fields` formats used by the demo migrations are also supported.
Flat field names are required except names containing `dependent`; they do not
specify value types. Object-style fields support `text`, `textarea`, `select`,
`date`, `number`, and `currency`, with their declared required and select
option rules. An existing invalid or unsupported schema prevents submission
writes with a `409 Conflict` until the template is corrected.

## Requirements

- .NET 10 SDK or a newer compatible SDK with the .NET 10 runtime
- SQL Server or Azure SQL database
- A Microsoft Entra tenant and API app registration for authenticated requests

## Build, test, and check formatting

From the repository root:

```powershell
dotnet restore WorkLedger.slnx
dotnet build WorkLedger.slnx --no-restore
dotnet test WorkLedger.slnx --no-build
dotnet format WorkLedger.slnx --verify-no-changes --no-restore
```

`dotnet format` checks formatting and configured .NET analyzers; there is no
separate lint command.

## Run locally

Configure these values in your shell or a local secret store. Use a dedicated
development database and never commit real credentials.

```powershell
$env:Authentication__Authority = 'https://login.microsoftonline.com/<TENANT_ID>/v2.0'
$env:Authentication__Audience = '<API_APPLICATION_ID>'
$env:ConnectionStrings__DefaultConnection = '<SQL_SERVER_CONNECTION_STRING>'
$env:Cors__AllowedOrigins__0 = 'http://localhost:4200'
```

Apply the EF Core migrations to the development database before using the API.
The current migration set does not seed a tenant, templates, or submissions.
Databases that previously applied the removed demo-seed migrations keep their
existing rows and migration history; removing migration source files does not
delete applied data. With the .NET 10 EF CLI installed:

```powershell
dotnet ef database update --project src\WorkLedger.Infrastructure --startup-project src\WorkLedger.Api
```

Then start the API:

```powershell
dotnet run --project src\WorkLedger.Api --launch-profile https
```

The HTTPS launch profile listens on `https://localhost:7273`; `/healthz` checks
database connectivity. Protected endpoints require an Entra access token and an
appropriate application role. See [authentication setup](docs/authentication.md)
for registration, roles, and the tenant model.

## API overview

| Endpoint | Purpose |
| --- | --- |
| `GET /healthz` | Database readiness |
| `GET`, `POST /api/tenants` | Read or create the current tenant |
| `GET`, `POST /api/templates` | List or create workflow templates |
| `GET`, `POST /api/submissions` | List or create submissions |
| `GET /api/submissions/{id}` | Read a submission |
| `PUT /api/submissions/{id}/draft` | Correct an owned draft or rejected submission |
| `POST /api/submissions/{id}/transition` | Request a valid status transition |
| `GET /api/submissions/{id}/audit` | Read a submission's activity |

Submission states are Draft, Submitted, InReview, Approved, and Rejected.
Permissions are enforced by the API, not by frontend visibility.

## Known limitations

- Reviewers and Admins cannot decide their own submissions. Read access is still
  tenant-wide: any role with the Read policy can read submissions and audit
  history in its tenant; reads are not restricted to the creator.
- Authorization checks the tenant and app-role claims but does not require the
  delegated `access_as_user` scope. Decide whether app-only tokens should be
  accepted before using this API beyond the demo.
- Terraform configures the API with SQL administrator credentials. Use a
  least-privileged database identity and protect Terraform state before
  production.
- If no CORS origins are configured, the API currently allows any origin.
  Configure explicit origins for the deployed UI and fail closed in production.

## Deployment

[`pipelines/`](pipelines/) contains the Azure DevOps build and deployment
pipeline; [`infra/`](infra/) contains its Terraform configuration. Supply
environment-specific authentication, database, and CORS settings through the
deployment configuration. Review migration and infrastructure plans before
applying them, and keep credentials and Terraform state private.
Only `main` deploys; other branches do not provision a separate environment.
Previously provisioned interview resources and their Terraform state are not
removed by the pipeline and must be reviewed separately before any cleanup.

## Project structure

```text
src/WorkLedger.Api/             HTTP endpoints, authentication, and middleware
src/WorkLedger.Core/            Entities, contracts, validation, state machine
src/WorkLedger.Infrastructure/  EF Core context and migrations
tests/WorkLedger.Tests/         Focused API and domain tests
infra/                          Azure infrastructure
pipelines/                      Build and deployment pipeline
```
