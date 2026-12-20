using System.Reflection;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

// Pause is bounded to live phases, but aborting is deliberately allowed while paused and neither Reject nor
// Cancel used to clear the flag. Resume checked only IsPaused, so a rejected-while-paused project could be
// resumed: audit cleared, ProjectResumedDomainEvent raised, activity log reading Paused → Rejected → Resumed.
// IsPaused is exposed on both project DTOs, so until someone triggered that, the terminal project rendered as
// paused. These pin both halves of the fix.
public class ProjectPauseTerminalizationTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly ProjectPeriod Period =
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Guid Actor = Guid.NewGuid();

    private static ProjectAggregate New() => ProjectAggregate.Create(
        "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Period, ProjectPriority.High, Guid.NewGuid(), 1.5m);

    private static ProjectAggregate PausedProposal()
    {
        var p = New();
        p.Submit(Now);
        p.Pause("donor froze", Actor, Now);
        return p;
    }

    private static void AssertPauseAxisCleared(ProjectAggregate p)
    {
        Assert.False(p.IsPaused);
        Assert.Null(p.PauseReason);
        Assert.Null(p.PausedByUserId);
        Assert.Null(p.PausedOnUtc);
    }

    [Fact]
    public void Reject_OnPausedProject_EndsThePause()
    {
        var p = PausedProposal();

        p.Reject(Actor, "not funded", Now);

        Assert.Equal(ProjectStatus.Rejected, p.Status);
        Assert.Equal("not funded", p.RejectionReason);
        AssertPauseAxisCleared(p);
    }

    [Fact]
    public void Cancel_OnPausedProject_EndsThePause()
    {
        var p = PausedProposal();

        p.Cancel(Actor, "donor withdrew", Now);

        Assert.Equal(ProjectStatus.Cancelled, p.Status);
        Assert.Equal("donor withdrew", p.CancellationReason);
        AssertPauseAxisCleared(p);
    }

    // Ending the pause is not the same act as resuming, and the log must not claim otherwise.
    [Fact]
    public void Terminalizing_DoesNotRaiseAResumeEvent()
    {
        var rejected = PausedProposal();
        rejected.Reject(Actor, "not funded", Now);

        var cancelled = PausedProposal();
        cancelled.Cancel(Actor, "donor withdrew", Now);

        Assert.DoesNotContain(rejected.DomainEvents, e => e is ProjectResumedDomainEvent);
        Assert.DoesNotContain(cancelled.DomainEvents, e => e is ProjectResumedDomainEvent);
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Proposal")]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public void Resume_WhenNotPaused_IsANoOpAtAnyStatus(string status)
    {
        var p = New();
        switch (status)
        {
            case "Proposal": p.Submit(Now); break;
            case "Rejected": p.Submit(Now); p.Reject(Actor, "not funded", Now); break;
            case "Cancelled": p.Cancel(Actor, "donor withdrew", Now); break;
        }

        var before = p.Status;

        // Must not throw: the caller is asking for the state the project already holds.
        p.Resume(Now);

        Assert.Equal(before, p.Status);
        Assert.False(p.IsPaused);
        Assert.DoesNotContain(p.DomainEvents, e => e is ProjectResumedDomainEvent);
    }

    // After the fix above this state is unreachable through the transitions, which is the point: the guard
    // covers the case they stop producing. Building it directly is the only way to exercise it.
    [Fact]
    public void Resume_OnATerminalProjectThatIsSomehowPaused_IsRejected()
    {
        var p = New();
        p.Cancel(Actor, "donor withdrew", Now);
        ForcePaused(p);

        Assert.Throws<BusinessRuleViolationException>(() => p.Resume(Now));
        Assert.True(p.IsPaused);
    }

    [Fact]
    public void Resume_OnALivePausedProject_StillWorks()
    {
        var p = PausedProposal();

        p.Resume(Now);

        AssertPauseAxisCleared(p);
        Assert.Contains(p.DomainEvents, e => e is ProjectResumedDomainEvent);
    }

    /// <summary>Sets the pause flag behind the transitions, to reconstruct the state that used to be reachable.
    /// Reflection is deliberate: reaching it through the public surface is exactly what this change made
    /// impossible, so a test that did would be asserting the bug still exists.</summary>
    private static void ForcePaused(ProjectAggregate project)
    {
        typeof(ProjectAggregate)
            .GetProperty(nameof(ProjectAggregate.IsPaused), BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(project, true);
    }
}
