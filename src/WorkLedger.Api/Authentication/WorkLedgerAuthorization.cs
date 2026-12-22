using Microsoft.AspNetCore.Authorization;

namespace WorkLedger.Api.Authentication;

public static class WorkLedgerRoles
{
    public const string Reader = "WorkLedger.Reader";
    public const string Writer = "WorkLedger.Writer";
    public const string Reviewer = "WorkLedger.Reviewer";
    public const string Admin = "WorkLedger.Admin";
}

public static class WorkLedgerAuthorization
{
    public const string Read = "WorkLedger.Read";
    public const string Write = "WorkLedger.Write";
    public const string Transition = "WorkLedger.Transition";
    public const string Admin = "WorkLedger.Admin";

    public static void AddPolicies(AuthorizationOptions options)
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();

        AddRolePolicy(options, Read,
            WorkLedgerRoles.Reader, WorkLedgerRoles.Writer, WorkLedgerRoles.Reviewer, WorkLedgerRoles.Admin);
        AddRolePolicy(options, Write, WorkLedgerRoles.Writer, WorkLedgerRoles.Admin);
        AddRolePolicy(options, Transition, WorkLedgerRoles.Reviewer, WorkLedgerRoles.Admin);
        AddRolePolicy(options, Admin, WorkLedgerRoles.Admin);
    }

    private static void AddRolePolicy(AuthorizationOptions options, string policyName, params string[] roles)
    {
        options.AddPolicy(policyName, policy =>
            policy.RequireAuthenticatedUser()
                .RequireAssertion(context =>
                    Guid.TryParse(context.User.FindFirst("tid")?.Value, out _))
                .RequireRole(roles));
    }
}
