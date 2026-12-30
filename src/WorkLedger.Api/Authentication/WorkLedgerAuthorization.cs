using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using WorkLedger.Core.Entities;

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

    public static bool CanTransitionSubmission(
        ClaimsPrincipal user, Submission submission, SubmissionStatus target)
    {
        var actorId = EntraClaims.GetActorUserId(user);
        var isOwnerWriter = CanUpdateOwnSubmission(user, submission);

        if (submission.Status == SubmissionStatus.Draft
            && target == SubmissionStatus.Submitted)
        {
            return isOwnerWriter;
        }

        if (submission.Status == SubmissionStatus.Rejected
            && target == SubmissionStatus.Draft)
        {
            return isOwnerWriter;
        }

        return !string.IsNullOrWhiteSpace(actorId)
            && !string.Equals(actorId, submission.CreatedByUserId, StringComparison.OrdinalIgnoreCase)
            && (user.IsInRole(WorkLedgerRoles.Reviewer)
                || user.IsInRole(WorkLedgerRoles.Admin));
    }

    public static bool CanUpdateOwnSubmission(
        ClaimsPrincipal user, Submission submission)
    {
        var actorId = EntraClaims.GetActorUserId(user);
        return !string.IsNullOrWhiteSpace(actorId)
            && actorId == submission.CreatedByUserId
            && (user.IsInRole(WorkLedgerRoles.Writer)
                || user.IsInRole(WorkLedgerRoles.Admin));
    }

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
