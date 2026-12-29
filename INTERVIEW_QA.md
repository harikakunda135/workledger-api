# WorkLedger Interview Q&A

The UI is branded **FlowLedger**; the API is **WorkLedger**.

- Backend: https://github.com/harikakunda135/workledger-api
- Frontend: https://github.com/harikakunda135/workledger-ui

## 30-second introduction

**Q: Give me a 30-second overview of the project.**

WorkLedger is a tenant-scoped workflow and approval application for requests such as
timesheets, expenses, and purchases. Each request type is a template with a JSON
schema, and the Angular UI builds the form from that schema. A request moves through
Draft, Submitted, InReview, and Approved or Rejected. The .NET 10 API authenticates
Microsoft Entra ID tokens, enforces roles and ownership, validates payloads and state
transitions, and records an audit history in SQL Server through EF Core.

**Q: Why did you build this project?**

I wanted more than CRUD: a complete workflow that lets me explain authentication,
authorization, tenant isolation, state machines, dynamic validation, concurrency,
auditability, testing, and deployment tradeoffs.

**Q: What is the main demo scenario?**

An employee creates a weekly timesheet and submits it. A reviewer starts the review
and approves it, or rejects it with a comment. After a rejection the owner corrects
it, returns it to draft, and resubmits. The activity timeline shows each step.

## Architecture

**Q: Describe the architecture.**

The backend is a small modular monolith:

- `WorkLedger.Api`: controllers, JWT authentication, authorization policies, and
  exception handling.
- `WorkLedger.Core`: entities, DTO records, the state machine, and the schema
  validator.
- `WorkLedger.Infrastructure`: `WorkflowDbContext`, query filters, and migrations.

The frontend is a separate Angular SPA with standalone components, lazy-loaded
routes, route guards, MSAL sign-in, one typed API service, and an in-memory demo
mode.

**Q: Walk me through a request from click to database.**

1. The component calls `WorkLedgerApiService`.
2. An HTTP interceptor gets an access token silently and adds it as a bearer token.
3. JWT middleware validates the token.
4. The authorization policy checks the `tid` claim and app role.
5. The controller loads data through tenant-filtered EF queries.
6. It checks ownership, the state transition, and the payload.
7. The change and its audit event are saved in one `SaveChangesAsync` call.
8. A DTO is returned, never the EF entity.

**Q: Why not microservices?**

There is one workflow and one relational database. Splitting it would add network
failures, distributed transactions, and operational work with no current benefit.

**Q: Why no repository pattern or CQRS?**

I kept data access direct because EF Core's `DbContext` already handles data access
and tracks changes, and the queries are straightforward. I would introduce a
repository or service if queries became complex or duplicated, not just to add a
pattern. If controller logic grows, `SubmissionsController` is a candidate for
extracting a service. The layered architecture and workflow state machine are
already useful design choices to discuss.

**Q: Why store the payload as JSON?**

Request types differ, so a schema per template lets me add one without a migration.
The cost is that the database cannot easily constrain, index, or report on fields
inside the payload. If reporting on a field mattered, I would promote it to a column
or a computed column.

## Workflow and validation

**Q: What are the allowed transitions?**

| From | To |
| --- | --- |
| Draft | Submitted |
| Submitted | InReview, Rejected |
| InReview | Approved, Rejected |
| Rejected | Draft |
| Approved | none (terminal) |

An invalid jump returns `409 Conflict` with `ProblemDetails` that include the current
and target status. The state machine is in `Core`, so it is easy to unit test.

**Q: Who can perform each transition?**

The owner, with the Writer or Admin role, submits a draft and returns a rejected
request to draft. Reviewers and Admins make review decisions.

**Q: Can a reviewer approve their own request?**

Yes, today they can. A user with both rights is not blocked. For real approvals I
would enforce separation of duties: the reviewer's ID must differ from
`CreatedByUserId`.

**Q: How does dynamic validation work?**

The API accepts a deliberately small subset of JSON Schema: typed `properties`,
`required`, numeric ranges, string lengths, `enum`, a few formats, and string arrays.
Unknown keywords are rejected instead of silently ignored. A legacy `fields` format
is also supported for seeded templates. The UI validates for user experience; the API
is the authority.

**Q: Why write a validator instead of using a JSON Schema library?**

It keeps the supported surface small and predictable for a demo. It is not full JSON
Schema; email validation, for example, only checks for `@`. For production I would
evaluate an established library.

**Q: When is the payload validated?**

On create and on draft correction. It is not revalidated on submit or approve. If
templates become editable, I would add template versioning and pin each submission
to a version.

## Authentication and authorization

**Q: How does Entra authentication work end to end?**

The SPA uses its own app registration and requests the `access_as_user` scope on the
API. MSAL caches tokens in session storage. The interceptor adds the token only to
requests for the API base URL. The API validates it against the authority and
audience, then reads `tid`, `oid` (or `sub`), and `roles`.

**Q: What roles exist?**

| Role | Capability |
| --- | --- |
| Reader | Read templates, submissions, and audit history |
| Writer | Also create templates and submissions, and manage their own |
| Reviewer | Read and make review decisions |
| Admin | All of the above, plus create the tenant record |

**Q: Why does the transition endpoint use only the Read policy?**

The required permission depends on the current status, the target status, and
ownership, which a static attribute cannot express. The controller applies that
resource-based check after loading the record.

**Q: Are Angular guards a security boundary?**

No. Guards and hidden buttons improve navigation only. A user can edit browser
storage, so the API checks every request.

**Q: Where do the UI and API permissions differ?**

- The API lets Writers create templates, but the UI shows the templates page only to
  Admins.
- The UI shows "Submit for review" to a reviewer on someone else's draft, and the API
  correctly returns `403`. The UI button should check ownership.

## Multi-tenancy

**Q: How is tenant isolation enforced?**

The tenant ID comes from the signed `tid` claim, never from a header or request body.
EF global query filters scope templates, submissions, and audit events, and new rows
get the tenant ID from the server. `Tenant` itself is filtered explicitly in its
controller.

**Q: Are query filters enough?**

No. They do not apply to raw SQL, can be bypassed with `IgnoreQueryFilters`, and do
not validate inserts. I would add SQL Server integration tests that attempt
cross-tenant reads and writes.

**Q: Is this truly multi-customer SaaS?**

Not yet. The app registration is single-tenant: one Entra directory maps to one
WorkLedger tenant. Multiple customers would need multi-tenant issuer validation and
a membership table that maps `(tid, oid)` to a tenant and role.

**Q: Can any user in a tenant see every submission?**

Yes. Any user with a read role sees all submissions and their audit history. If
timesheets must be private, reads need owner or manager scoping.

**Q: Shared database or database per tenant?**

Shared database with a tenant column, for cost and simplicity. I would use a
database per tenant only for a real need such as physical isolation or separate
retention or scaling.

## Idempotency and concurrency

**Q: How does idempotency work?**

Create accepts an `Idempotency-Key`. The API returns the existing submission for a
repeated key, and a filtered unique index on `(TenantId, IdempotencyKey)` handles a
race.

**Q: What are its limitations?**

- The UI reuses a key for an identical failed request while the submissions page
  remains open. Reloading or leaving the page loses pending keys; changing the
  payload uses a new key and may create another submission after an uncertain result.
- The API does not check that the reused key has the same user and payload. It should
  return `409` for a mismatch.
- A key over 200 characters fails at the database with a `500` instead of a `400`.
- Draft correction only records the key in the audit summary, and transitions do not
  use it.

**Q: How are concurrent updates handled?**

`Submission.RowVersion` is a SQL Server concurrency token. If two requests load the
same version and both save, the second gets `409`.

**Q: Does that protect a reviewer looking at a stale page?**

Only partly. The row version is not sent to the client, so it protects the time
between load and save in one request. The state machine rejects many stale actions,
but if a record was corrected and returned to the same status, an old tab could act
on content the reviewer never saw. I would return the row version (or an ETag) and
require it on mutations.

## Auditability

**Q: How is history recorded?**

Create, correction, and transition add an `AuditEvent` in the same save as the
change, so both succeed or both fail. It stores the actor, action, time, and a JSON
summary.

**Q: Is it really append-only?**

At application level: `SaveChanges` rejects modified or deleted audit entries. Bulk
operations, raw SQL, and direct database access bypass that, and some migration
rollbacks delete seeded audit rows. Production needs database permissions, such as
denying `UPDATE` and `DELETE`, or an immutable store.

**Q: What does a correction record?**

The status change and idempotency key, not the old and new payload. A compliance
system would need a redacted before/after diff or payload versions.

## Error handling

**Q: What errors does the API return?**

`400` validation problems, `401`, `403`, `404`, and `409` `ProblemDetails` for invalid
transitions, concurrency conflicts, a non-editable submission, an unavailable
template, or a duplicate code or tenant.

**Q: How does the UI handle them?**

The API service converts errors to one shape, and pages show loading, error, and
retry states. It displays `ProblemDetails` detail and validation errors for client
errors, with a generic fallback when details are unavailable.

## Frontend

**Q: Which Angular features did you use?**

Angular 22 standalone components, lazy-loaded routes, functional guards and
interceptors, signals and computed state in the auth and role services, `effect` on
the dashboard, typed `HttpClient` calls, and RxJS.

**Q: Why do components call `ChangeDetectorRef.detectChanges()`?**

The app has no Zone.js, and the page components keep state in plain fields, so an
async response does not automatically refresh the view. Moving that state to signals
would remove the manual calls. That is my first frontend cleanup.

**Q: How is the form generated?**

The form component parses the template's schema into field descriptors, picks an
input type from the type and format, validates, and emits a payload string.

**Q: Does every template render?**

No. Legacy templates with object-style field definitions, including the seeded
`EXPENSE_REPORT`, are accepted by the API, but the UI form reads only string field
names, so it shows no fields. I would support both shapes in the parser or migrate
the seed to the `properties` format.

**Q: How does demo mode work?**

A session flag signs in a fictional user with all roles, and the API service returns
in-memory data without calling the backend. It resets on reload. It imitates the
transition rules but is not proof of server behavior: its templates differ from the
database seed and it does not enforce ownership or server validation.

**Q: How do search, filters, and dashboard counts work?**

The UI loads the submissions and computes them in the browser. That is fine for a
small dataset but needs server-side paging, filtering, and aggregates as it grows.

## Performance, load, and scaling

**Q: What have you done for performance?**

Read queries use `AsNoTracking`, database calls are async with cancellation tokens,
routes and MSAL are lazy loaded, and there are indexes for tenant-scoped idempotency
keys, template codes, and audit lookups. I have not load tested, so I do not quote
capacity numbers.

**Q: What breaks first as data grows?**

The submissions list: no pagination, full payloads returned, and client-side
filtering. I would add keyset pagination and an index on
`(TenantId, Status, CreatedAt)`, then verify with query plans.

**Q: Can the API scale horizontally?**

It is stateless with bearer authentication, so instances can share the database. The
Basic SQL tier would likely become the constraint first. I would scale on measured
latency and database metrics.

**Q: Would you add caching or queues?**

Not yet. Templates are a reasonable cache candidate with tenant-specific keys.
Queues fit notifications or exports; workflow changes should stay transactional. An
outbox would be added when events must reliably leave the database.

**Q: Is there rate limiting?**

No. I would add ASP.NET Core rate limiting keyed on validated tenant and actor claims,
return `429` with `Retry-After`, and use a gateway if limits must span instances.

## Deployment and operations

**Q: How is it deployed?**

Azure DevOps pipelines deploy from `main`. The API pipeline builds, tests, provisions
with Terraform using workload identity federation, applies an EF migration bundle,
and deploys to a Linux App Service (B1) with Azure SQL Basic. The UI pipeline tests,
builds, and deploys to a free Static Web App, and stops if the Terraform plan would
delete anything.

**Q: How are secrets handled?**

SQL credentials come from an Azure DevOps variable group. They still end up in App
Service settings and Terraform state, and the app connects with the SQL admin login.
I would move to managed identity with least-privilege database permissions.

**Q: What infrastructure hardening is needed?**

The SQL server allows public network access from Azure services, so I would restrict
the network. CORS allows any origin when none is configured, so it should fail closed
outside development. The template `/weatherforecast` endpoint should be removed.

**Q: How are migrations handled?**

The pipeline applies them before deploying the app, so changes must be compatible
with the running version. Demo seed data is currently in migrations; for production
I would separate it.

**Q: What observability exists?**

`/healthz` checks database connectivity, and default ASP.NET Core logging is used. I
would add structured logs, traces, request and database latency metrics, and alerts,
without logging tokens or payloads.

**Q: What is the API base URL strategy in the UI?**

It is hard-coded in `msal-config.ts` with the client settings. These values are public,
but I would move them to per-environment configuration.

## Testing

**Q: What is tested?**

API xUnit tests cover the state machine, schema validator, claims and role rules,
audit append-only enforcement, and exception mapping. The UI has specs for the app,
dashboard, submissions, detail page, create form, and API service.

**Q: What is missing?**

Controller and SQL Server integration tests for tenant isolation, idempotency,
concurrency, and migrations, plus an end-to-end test with real Entra sign-in.

## Difficult follow-ups

**Q: What are the most important things you would fix first?**

1. Compare the actor and request when an idempotency key is reused, and make retries
   resilient to page reloads.
2. Send the row version to the client and require it on changes.
3. Render every template format the API accepts.
4. Add SQL Server integration tests for isolation and concurrency.

Self-approval is allowed for this demo; a production approval process may require
separation of duties.

**Q: Why SQL instead of NoSQL?**

The workflow needs transactions, unique constraints, and concurrency tokens. JSON
payload columns still give flexibility for different request types.

**Q: How would you add email notifications?**

Write an outbox record in the same transaction as the transition, and let a worker
send it idempotently with retries.

**Q: How would you add attachments, such as receipts?**

Private blob storage, short-lived upload and download access, size and type limits,
malware scanning, tenant-scoped keys, and audit events. It is not implemented today.

**Q: Is it production-ready?**

No. It is a working demo with clear boundaries. Separation of duties, retry safety,
read scoping, database-level audit protection, credential hardening, rate limiting,
integration tests, and monitoring come first.

**Q: What tradeoff are you most proud of?**

The design is direct and easy to trace: identity comes only from the token, the
transition rules live in one place, unsupported schemas are rejected, and each change
is saved atomically with its audit event.
