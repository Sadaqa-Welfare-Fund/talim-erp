using Talim.Erp.Srm.Application.Features.Projects.Commands.ChangeProjectStatus;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

// One Reason field on this command reaches two different columns — RejectionReason when the target is Rejected,
// CancellationReason when it is Cancelled — and neither was bounded, so a long reason died at UPDATE against
// varchar(1000) as an unhandled 500. The cancellation path is the one a status-conditioned rule would have
// missed, which is why it is asserted separately rather than folded into a single case.
public class ChangeProjectStatusReasonLengthTests
{
    private readonly ChangeProjectStatusCommandValidator _status = new();
    private readonly SetProjectPauseCommandValidator _pause = new();

    private static string Reason(int length) => new('a', length);

    private static ChangeProjectStatusCommand Cmd(string status, string? reason) =>
        new(Guid.NewGuid(), status, reason);

    [Theory]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public void ReasonAtMaxLength_Passes(string status)
    {
        Assert.True(_status.Validate(Cmd(status, Reason(Project.MaxReasonLength))).IsValid);
    }

    [Theory]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public void ReasonOverMaxLength_Fails(string status)
    {
        var result = _status.Validate(Cmd(status, Reason(Project.MaxReasonLength + 1)));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ChangeProjectStatusCommand.Reason));
    }

    // The added rule must not turn an optional field into a required one: cancelling without a reason is
    // legitimate, and only rejecting demands one.
    [Fact]
    public void NullReason_PassesOnCancellationPath()
    {
        Assert.True(_status.Validate(Cmd("Cancelled", reason: null)).IsValid);
    }

    [Fact]
    public void NullReason_StillFailsOnRejectionPath()
    {
        Assert.False(_status.Validate(Cmd("Rejected", reason: null)).IsValid);
    }

    // The pause validator dropped its `When(c => c.Reason is not null)` when it moved to the constant, on the
    // claim that MaximumLength passes null by itself. This is that claim, asserted.
    [Fact]
    public void PauseValidator_AcceptsNullReason_AndStillBoundsLength()
    {
        Assert.True(_pause.Validate(new SetProjectPauseCommand(Guid.NewGuid(), IsPaused: true, Reason: null)).IsValid);
        Assert.True(_pause.Validate(
            new SetProjectPauseCommand(Guid.NewGuid(), IsPaused: true, Reason: Reason(Project.MaxReasonLength))).IsValid);
        Assert.False(_pause.Validate(
            new SetProjectPauseCommand(Guid.NewGuid(), IsPaused: true, Reason: Reason(Project.MaxReasonLength + 1))).IsValid);
    }
}
