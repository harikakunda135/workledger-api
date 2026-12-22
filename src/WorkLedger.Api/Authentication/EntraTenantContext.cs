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
}
