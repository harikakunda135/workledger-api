# WorkLedger Conventions

## Architecture
- Multi-tenant workflow & compliance portal. Keep domain names generic until renamed.
- Every tenant-owned entity implements `ITenantEntity` (`TenantId`). Never bypass EF global query filters unless explicitly requested.
- Mutations must validate state transitions (`409 Conflict` with `ProblemDetails` on invalid jump) and support `Idempotency-Key` header.
- Record every state/data change in `AuditEvent` (append-only; never update/delete).

## Backend (.NET 10 / EF Core / SQL)
- Primary constructors, `async`/`await` with `CancellationToken`, explicit DTOs (no exposing EF entities).
- Use `AsNoTracking()` for read queries. No raw SQL string interpolation.
- Validate inputs before DB writes. Keep controllers/endpoints thin.

## Frontend (Angular)
- Standalone components, Signals/computed state, typed `HttpClient` services.
- Route guards for auth/role; clean loading, empty, and error states on every view.

## Terraform & Azure DevOps
- Pin `azurerm` ~> 5.0; parameterize `prefix`, `env`, and `location`.
- Keep secrets in Azure DevOps Variable Groups; never commit secrets or `.tfstate`.
- Prefer free/serverless SKUs for low-cost environments.

## Workflow Rules
- Make minimal, targeted edits. Do not rewrite unrelated files.
- When asked to fix an error, patch only the failing block.