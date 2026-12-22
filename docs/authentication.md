# Authentication and authorization

## Explain the API in an interview

> WorkLedger is a .NET API for creating workflow templates and tracking submissions. Requests are split into tenant, template, and submission controllers. Entra ID authenticates the caller; role policies decide which actions they can perform. The API takes tenant and actor identity from validated token claims, EF Core scopes tenant-owned data, and every write records an append-only audit event. Submission transitions go through a state machine, so invalid jumps return `409 Conflict`.

Request flow:

1. The client signs in with Entra ID and sends an access token.
2. JWT bearer middleware validates the token; the controller's authorization policy checks its role.
3. `ITenantContext` reads the validated `tid` claim. EF Core query filters scope templates, submissions, and audit events to that tenant.
4. Controllers validate the request and persist explicit DTO-backed operations. Writes record the token's `oid` as the actor.

## Cost-conscious interview setup

This API uses Microsoft Entra ID to issue access tokens; it does not mint JWTs itself. Microsoft Entra ID Free is included with Microsoft cloud subscriptions. Basic app registration and OAuth/OIDC do not add a per-token charge. The existing App Service and SQL resources remain the primary ongoing costs. External users are billed under Entra External ID's monthly active user model, with the first 50,000 MAUs free; avoid premium add-ons such as SMS verification for this demo.

- [Microsoft Entra licensing](https://learn.microsoft.com/entra/fundamentals/licensing)
- [Microsoft Entra External ID pricing](https://azure.microsoft.com/pricing/details/microsoft-entra-external-id/)

## Register the API

1. In the existing Entra workforce tenant, create a single-tenant app registration for WorkLedger API.
2. Under **Expose an API**, set its Application ID URI to `api://<API_CLIENT_ID>` and add a delegated scope named `access_as_user`.
3. Add app roles with these exact values and allow assignment to users/groups:
   - `WorkLedger.Reader`
   - `WorkLedger.Writer`
   - `WorkLedger.Reviewer`
   - `WorkLedger.Admin`
4. Assign the appropriate role to each demo user on the API's Enterprise application.
5. Configure these app settings for the API:
   - `Authentication__Authority=https://login.microsoftonline.com/<TENANT_ID>/v2.0`
   - `Authentication__Audience=<API_CLIENT_ID>`

For v2.0 access tokens, `aud` is the API's client ID (GUID), so configure the audience as that GUID. The client still requests the API scope using its Application ID URI. See [Microsoft's access token claims reference](https://learn.microsoft.com/entra/identity-platform/access-token-claims-reference).

The API rejects startup if either setting is missing. Terraform owns App Service settings in this project, so supply both values through the pipeline rather than relying on portal-only settings that a later Terraform apply can remove.

The pipeline supplies the tenant-specific authority using `azureTenantId` and the API audience using `apiApplicationId` for both the development and interview App Services.

## Get a token as a client

Register a separate client application and grant it the API's `access_as_user` delegated permission. For a browser app or Postman, use the OAuth 2.0 authorization-code flow with PKCE; do not create or share a static bearer token. The user signs in to Entra, and the client requests a token for:

```text
api://<API_CLIENT_ID>/access_as_user
```

Send the issued access token as `Authorization: Bearer <access-token>`. Entra controls token signing and lifetime; the API validates issuer, signature, audience, expiry, tenant claim, and app-role claims using Entra's OpenID Connect metadata.

Expected authorization behavior:

- No token: `401 Unauthorized`.
- Valid token without a required role: `403 Forbidden`.
- Reader: can list/read templates and submissions.
- Writer: can create templates/submissions.
- Reviewer: can transition submissions.
- Admin: can create a WorkLedger tenant.

The API ignores `X-Tenant-Id` and user IDs in request bodies. The signed `tid` claim scopes EF Core queries; the signed `oid` (or `sub`) claim is recorded as the actor in audit events.

## Demo boundary and production design

For this low-cost demo, one Entra directory maps to one WorkLedger tenant (`Tenant.Id == tid`). Create that tenant once with a user assigned `WorkLedger.Admin`. For a production SaaS supporting multiple customer directories, validate multi-tenant issuers and resolve the user's `(tid, oid)` to an explicit tenant membership and role in application data; do not treat an unverified header or arbitrary token claim as tenant membership. Use authorization-code + PKCE for user-facing clients and managed identity or certificate-based client credentials for trusted services. Never distribute a reusable access token or client secret to an interviewer.
