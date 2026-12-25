# WorkLedger Frontend Build Guide

This guide is a manual scaffold plan for the Angular client, with focused Copilot tasks for implementation. The goal is a small, explainable interview demo that signs in with Entra ID, calls the existing API, and makes role-based behavior visible without moving authorization out of the API.

## 1. Scaffold the Angular app

From the repository root, create a standalone Angular application alongside the .NET projects:

```powershell
npx @angular/cli@latest new workledger-web --directory src\WorkLedger.Web --routing --style=scss --standalone --skip-git --defaults
Set-Location src\WorkLedger.Web
npm install @azure/msal-browser @azure/msal-angular
```

`--skip-git` keeps Angular CLI from creating a nested Git repository. Keep the generated `package-lock.json`; do not commit `node_modules` or build output.

Start with a small feature set:

- Sign in and sign out.
- Show the signed-in account and its WorkLedger role.
- List workflow templates and submissions.
- Show helpful loading, empty, unauthorized, forbidden, and API error states.
- Add create/transition actions only when testing with Writer, Reviewer, or Admin accounts.

Avoid adding a large dashboard template or dynamic form engine initially. Explainable, typed API calls are more valuable for this demo.

## 2. Connect to the existing Entra registrations

Use the existing **WorkLedger Web Client** SPA registration:

| Setting | Value |
| --- | --- |
| Client ID | `16096503-1021-45ed-a8a5-69534c00989f` |
| Tenant ID | `7ada774b-a422-4f34-b1f7-f9b5d8e749e9` |
| Local redirect URI | `http://localhost:4200` |
| MSAL authority | `https://login.microsoftonline.com/7ada774b-a422-4f34-b1f7-f9b5d8e749e9` |
| API scope | `api://f34aadcf-7dd4-4b70-aa79-83351017c9e0/access_as_user` |

Use MSAL authorization-code flow with PKCE. Configure MSAL to request the API scope and attach the resulting **access token** to requests to the WorkLedger API. Do not use an ID token as the API bearer token. A SPA must not contain a client secret; never log or commit access tokens.

The local API base URL is:

```text
https://app-wldemoloidca-api-dev.azurewebsites.net
```

Keep the API URL in frontend environment/runtime configuration so a future hosted environment can use its own API URL. Client IDs and URLs are public client configuration, not secrets.

### CORS for local development

The API must allow the Angular origin. In the Azure DevOps `workledger-demo` variable group, set `ALLOWED_ORIGINS` to the JSON array:

```text
["http://localhost:4200"]
```

Terraform owns the API CORS settings. Apply the configuration through the normal pipeline rather than relying on a portal-only change. When the frontend is hosted, add its actual HTTPS origin and register its redirect URI in the SPA app registration.

## 3. Use the existing API contract

The API uses explicit DTOs. Keep Angular interfaces aligned with the request/response records in [`WorkflowContracts.cs`](../src/WorkLedger.Core/WorkflowContracts.cs); do not mirror EF Core entities.

| Endpoint | Access | Purpose |
| --- | --- | --- |
| `GET /healthz` | Anonymous | API and database health |
| `GET /api/tenants` | Reader, Writer, Reviewer, Admin | Read the current directory tenant |
| `POST /api/tenants` | Admin | Create the WorkLedger tenant once |
| `GET /api/templates` | Reader, Writer, Reviewer, Admin | List templates |
| `POST /api/templates` | Writer, Admin | Create a template |
| `GET /api/submissions` | Reader, Writer, Reviewer, Admin | List submissions; optional `status` filter |
| `GET /api/submissions/{id}` | Reader, Writer, Reviewer, Admin | Read one submission |
| `GET /api/submissions/{id}/audit` | Reader, Writer, Reviewer, Admin | Read its audit events |
| `POST /api/submissions` | Writer, Admin | Create a submission |
| `POST /api/submissions/{id}/transition` | Reviewer, Admin | Move a submission to a valid next state |

Important request details:

- Create template: `{ "code": "...", "name": "...", "schemaJson": "{\"type\":\"object\"}", "isActive": true }`
- Create submission: `{ "templateId": "<guid>", "payloadJson": "{\"field\":\"value\"}" }`
- Transition: `{ "targetStatus": 1, "reason": "..." }` (`SubmissionStatus.Submitted`)
- Include an `Idempotency-Key` header when creating a submission.
- `schemaJson` and `payloadJson` are JSON **strings** in the API DTOs.
- With the current API JSON settings, `SubmissionStatus` is serialized as a number: `0` Draft, `1` Submitted, `2` InReview, `3` Approved, `4` Rejected.
- Do not send tenant IDs or actor IDs from the browser. The API derives them from validated token claims.

The backend enforces these role capabilities:

| App role | Read | Write | Transition | Create tenant |
| --- | --- | --- | --- | --- |
| `WorkLedger.Reader` | Yes | No | No | No |
| `WorkLedger.Writer` | Yes | Yes | No | No |
| `WorkLedger.Reviewer` | Yes | No | Yes | No |
| `WorkLedger.Admin` | Yes | Yes | Yes | Yes |

The frontend may hide actions the current role cannot use, but this is only presentation. Keep API authorization authoritative. Show `401` as a sign-in/session issue, `403` as insufficient permission, and `409` as a workflow or conflict response.

Submission states are `Draft`, `Submitted`, `InReview`, `Approved`, and `Rejected`. Valid transitions are Draft -> Submitted; Submitted -> InReview or Rejected; InReview -> Approved or Rejected; Rejected -> Draft.

## 4. Implement in small Copilot-assisted steps

Give Copilot only the relevant context for each task. Keep changes inside `src/WorkLedger.Web` unless a task explicitly requires API or infrastructure work.

1. **App shell and routes**
   - Add a simple navigation shell and routes for templates, submissions, and sign-in.
   - Use standalone components and Angular signals/computed state.
2. **MSAL authentication**
   - Configure the client ID, tenant authority, local redirect URI, and API scope above.
   - Add sign-in/sign-out and an authentication guard.
   - Do not print tokens or create a client secret.
3. **Typed API client**
   - Add DTO interfaces and a typed `HttpClient` service for the listed endpoints.
   - Attach a bearer token only to requests for the WorkLedger API.
4. **Read-only Reader experience**
   - Call `GET /api/templates` and `GET /api/submissions`.
   - Include loading, empty, error, and retry states. This is the first end-to-end milestone.
5. **Role-aware actions**
   - Add create and transition screens only after the read flow works.
   - Keep role checks in the API; use UI checks only to avoid offering unavailable actions.
6. **Tests and polish**
   - Add focused tests for API service behavior, auth guards, and empty/error states.
   - Keep layout responsive and accessible; avoid unrelated styling or dependencies.

Example Copilot prompt for the first authenticated API feature:

> In `src/WorkLedger.Web`, implement a standalone templates page that uses the existing MSAL configuration and a typed WorkLedger API service. Call `GET /api/templates`, attach the API access token through the MSAL interceptor, and show loading, empty, 401, 403, and retryable error states. Do not change the .NET API or Terraform, do not log tokens, and add focused tests for the page's states.

## 5. Run and verify locally

From `src\WorkLedger.Web`:

```powershell
npm start
npm test
npm run build
```

Open `http://localhost:4200`, sign in as the invited Reader, and verify:

1. The app obtains a token for the WorkLedger API scope.
2. `GET /api/templates` returns `200` (an empty array is a valid empty-state result).
3. A protected request with no token returns `401`.
4. A Reader attempting a Writer-only or Reviewer-only action gets `403`.
5. The UI displays API errors without exposing tokens or internal exception details.

Opening a protected API URL directly in a browser is expected to return `401`; address-bar navigation does not attach an API access token. `/healthz` is the anonymous health endpoint.

## 6. Deploy only after the local flow works

The current Azure DevOps pipeline builds and deploys the API; it does not yet build or deploy this Angular app. For a low-cost demo, first deploy the static frontend to a free static hosting option, then add a separate frontend build/deploy step to CI/CD.

Before using a hosted frontend:

1. Add its exact HTTPS callback URL to the **WorkLedger Web Client** SPA redirect URIs.
2. Add its exact HTTPS origin to the API's `ALLOWED_ORIGINS` JSON array.
3. Configure the hosted API URL in the frontend.
4. Build and verify sign-in, a Reader API call, and forbidden-role behavior before sharing the demo.

See [authentication.md](./authentication.md) for the broader Entra setup and production boundary.
