using System.Security.Claims;
using WorkLedger.Infrastructure;

namespace WorkLedger.Api.Authentication;

public sealed class EntraTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public Guid TenantId
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.User.FindFirstValue("tid");
            return Guid.TryParse(value, out var tenantId) ? tenantId : Guid.Empty;
        }
    }
}

public static class EntraClaims
{
    public static string? GetActorUserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue("oid") ?? principal.FindFirstValue("sub");

    public static string? GetActorUserEmail(ClaimsPrincipal principal)
    {
        var email = principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue("email");
        if (string.IsNullOrWhiteSpace(email))
        {
            var userName = principal.FindFirstValue("preferred_username")
                ?? principal.FindFirstValue("upn");
            email = userName?.Contains('@') == true ? userName : null;
        }

        return string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }
}
