using WorkLedger.Core;
using WorkLedger.Core.Entities;

namespace WorkLedger.Tests;

public class SubmissionStateMachineTests
{
    [Theory]
    [InlineData(SubmissionStatus.Draft, SubmissionStatus.Submitted)]
    [InlineData(SubmissionStatus.Submitted, SubmissionStatus.InReview)]
    [InlineData(SubmissionStatus.InReview, SubmissionStatus.Approved)]
    [InlineData(SubmissionStatus.Rejected, SubmissionStatus.Draft)]
    public void ValidTransitionsAreAllowed(SubmissionStatus current, SubmissionStatus target)
    {
        Assert.True(SubmissionStateMachine.CanTransition(current, target));
        SubmissionStateMachine.EnsureValidTransition(current, target);
    }

    [Theory]
    [InlineData(SubmissionStatus.Draft, SubmissionStatus.Approved)]
    [InlineData(SubmissionStatus.Approved, SubmissionStatus.Draft)]
    [InlineData(SubmissionStatus.Submitted, SubmissionStatus.Approved)]
    [InlineData(SubmissionStatus.InReview, SubmissionStatus.Submitted)]
    public void InvalidTransitionsAreRejected(SubmissionStatus current, SubmissionStatus target)
    {
        Assert.False(SubmissionStateMachine.CanTransition(current, target));

        var exception = Assert.Throws<InvalidStateTransitionException>(
            () => SubmissionStateMachine.EnsureValidTransition(current, target));

        Assert.Equal(current, exception.Current);
        Assert.Equal(target, exception.Target);
    }
}
