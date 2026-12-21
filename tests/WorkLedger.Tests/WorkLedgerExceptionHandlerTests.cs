using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using WorkLedger.Api.Middleware;
using WorkLedger.Core;
using WorkLedger.Core.Entities;

namespace WorkLedger.Tests;

public class WorkLedgerExceptionHandlerTests
{
    [Fact]
    public async Task InvalidTransitionWritesConflictProblemDetails()
    {
        var handler = new WorkLedgerExceptionHandler();
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/submissions/1/transition";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(
            context,
            new InvalidStateTransitionException(SubmissionStatus.Draft, SubmissionStatus.Approved),
            CancellationToken.None);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.Equal("Invalid workflow state transition", document.RootElement.GetProperty("title").GetString());
        Assert.Equal("Draft", document.RootElement.GetProperty("currentStatus").GetString());
        Assert.Equal("Approved", document.RootElement.GetProperty("targetStatus").GetString());
    }

    [Fact]
    public async Task ConcurrencyConflictWritesConflictProblemDetails()
    {
        var handler = new WorkLedgerExceptionHandler();
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/submissions/1/transition";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(
            context,
            new DbUpdateConcurrencyException("The record was modified."),
            CancellationToken.None);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.Equal("Concurrency conflict", document.RootElement.GetProperty("title").GetString());
    }
}
