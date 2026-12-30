using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using WorkLedger.Api.Authentication;
using WorkLedger.Core.Entities;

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

    [Fact]
    public void WritersMayOnlySubmitTheirOwnDrafts()
    {
        var writer = CreatePrincipal(new Claim("oid", "owner"), new Claim("roles", WorkLedgerRoles.Writer));
        var submission = new Submission { CreatedByUserId = "owner", PayloadJson = "{}", Status = SubmissionStatus.Draft };

        Assert.True(WorkLedgerAuthorization.CanTransitionSubmission(writer, submission, SubmissionStatus.Submitted));
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(writer, submission, SubmissionStatus.Approved));
        submission.CreatedByUserId = "another-user";
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(writer, submission, SubmissionStatus.Submitted));
        submission.CreatedByUserId = "owner";
        submission.Status = SubmissionStatus.Submitted;
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(writer, submission, SubmissionStatus.InReview));

        var reader = CreatePrincipal(new Claim("oid", "owner"), new Claim("roles", WorkLedgerRoles.Reader));
        submission.Status = SubmissionStatus.Draft;
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(reader, submission, SubmissionStatus.Submitted));
        var reviewer = CreatePrincipal(new Claim("oid", "reviewer"), new Claim("roles", WorkLedgerRoles.Reviewer));
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(reviewer, submission, SubmissionStatus.Submitted));
        submission.Status = SubmissionStatus.Submitted;
        Assert.True(WorkLedgerAuthorization.CanTransitionSubmission(
            reviewer, submission, SubmissionStatus.InReview));
    }

    [Fact]
    public void ReviewersAndAdminsCannotDecideTheirOwnSubmissions()
    {
        var reviewer = CreatePrincipal(
            new Claim("oid", "reviewer-id"),
            new Claim("roles", WorkLedgerRoles.Reviewer));
        var admin = CreatePrincipal(
            new Claim("oid", "admin-id"),
            new Claim("roles", WorkLedgerRoles.Admin));
        var submission = new Submission
        {
            CreatedByUserId = "REVIEWER-ID",
            PayloadJson = "{}",
            Status = SubmissionStatus.InReview
        };

        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(
            reviewer, submission, SubmissionStatus.Approved));

        submission.CreatedByUserId = "admin-id";
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(
            admin, submission, SubmissionStatus.Rejected));

        submission.CreatedByUserId = "another-user";
        Assert.True(WorkLedgerAuthorization.CanTransitionSubmission(
            reviewer, submission, SubmissionStatus.Approved));
        Assert.True(WorkLedgerAuthorization.CanTransitionSubmission(
            admin, submission, SubmissionStatus.Rejected));
    }

    [Fact]
    public void WritersMayCorrectAndReopenOnlyTheirOwnRejectedSubmissions()
    {
        var writer = CreatePrincipal(new Claim("oid", "owner"), new Claim("roles", WorkLedgerRoles.Writer));
        var submission = new Submission
        {
            CreatedByUserId = "owner",
            PayloadJson = "{}",
            Status = SubmissionStatus.Rejected
        };

        Assert.True(WorkLedgerAuthorization.CanUpdateOwnSubmission(writer, submission));
        Assert.True(WorkLedgerAuthorization.CanTransitionSubmission(
            writer, submission, SubmissionStatus.Draft));

        submission.CreatedByUserId = "another-user";

        Assert.False(WorkLedgerAuthorization.CanUpdateOwnSubmission(writer, submission));
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(
            writer, submission, SubmissionStatus.Draft));

        var reviewer = CreatePrincipal(
            new Claim("oid", "owner"),
            new Claim("roles", WorkLedgerRoles.Reviewer));
        Assert.False(WorkLedgerAuthorization.CanTransitionSubmission(
            reviewer, submission, SubmissionStatus.Draft));
    }

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, "Bearer", "name", "roles"));
}
