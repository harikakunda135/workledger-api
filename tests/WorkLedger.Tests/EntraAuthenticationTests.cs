using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using WorkLedger.Api.Authentication;

namespace WorkLedger.Tests;

public class EntraAuthenticationTests
{
    [Fact]
    public void TenantContextUsesSignedTenantClaimInsteadOfRequestHeader()
    {
        var tenantId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Id"] = Guid.NewGuid().ToString();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("tid", tenantId.ToString())],
            authenticationType: "Bearer"));
        var accessor = new HttpContextAccessor { HttpContext = context };

        var tenantContext = new EntraTenantContext(accessor);

        Assert.Equal(tenantId, tenantContext.TenantId);
    }

    [Fact]
    public void TenantContextReturnsEmptyForMissingOrInvalidTenantClaim()
    {
        var context = new DefaultHttpContext();
        var accessor = new HttpContextAccessor { HttpContext = context };

        var tenantContext = new EntraTenantContext(accessor);

        Assert.Equal(Guid.Empty, tenantContext.TenantId);
    }

    [Fact]
    public void ActorIdPrefersEntraObjectIdAndFallsBackToSubject()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("oid", "entra-object-id"),
            new Claim("sub", "subject-id")
        ]));

        Assert.Equal("entra-object-id", EntraClaims.GetActorUserId(principal));

        var subjectPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "subject-id")]));
        Assert.Equal("subject-id", EntraClaims.GetActorUserId(subjectPrincipal));
    }

    [Fact]
    public void ActorEmailUsesEmailClaimOrEmailFormattedUsername()
    {
        var emailPrincipal = CreatePrincipal(new Claim("email", "creator@example.com "));
        var usernamePrincipal = CreatePrincipal(new Claim("preferred_username", "creator@example.com"));
        var nonEmailPrincipal = CreatePrincipal(new Claim("preferred_username", "creator"));

        Assert.Equal("creator@example.com", EntraClaims.GetActorUserEmail(emailPrincipal));
        Assert.Equal("creator@example.com", EntraClaims.GetActorUserEmail(usernamePrincipal));
        Assert.Null(EntraClaims.GetActorUserEmail(nonEmailPrincipal));
    }

    [Fact]
    public async Task RolePoliciesRequireTenantClaimAndSeparateReadWriteAccess()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddAuthorization(WorkLedgerAuthorization.AddPolicies)
            .BuildServiceProvider();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var reader = CreatePrincipal(
            new Claim("tid", Guid.NewGuid().ToString()),
            new Claim("roles", WorkLedgerRoles.Reader));

        Assert.True((await authorization.AuthorizeAsync(
            reader, resource: null, WorkLedgerAuthorization.Read)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(
            reader, resource: null, WorkLedgerAuthorization.Write)).Succeeded);

        var missingTenant = CreatePrincipal(new Claim("roles", WorkLedgerRoles.Admin));
        Assert.False((await authorization.AuthorizeAsync(
            missingTenant, resource: null, WorkLedgerAuthorization.Admin)).Succeeded);
    }

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Bearer", "name", "roles"));
}
