using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class ProjectTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly ProjectPeriod Period =
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Guid Actor = Guid.NewGuid();

    private static ProjectAggregate New() => ProjectAggregate.Create(
        "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Period, ProjectPriority.High, Guid.NewGuid(), 1.5m);

    [Fact]
    public void Create_BornDraft_RaisesCreated()
    {
        var p = New();
        Assert.Equal(ProjectStatus.Draft, p.Status);
        Assert.Equal("2026-RAM-YEM-01", p.Code);
        Assert.Equal(2026, p.Year);
        Assert.Contains(p.DomainEvents, e => e is ProjectCreatedDomainEvent);
    }

    [Fact]
    public void Create_YearBelowFloor_Rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProjectAggregate.Create(
            "Too Early", "2024-RAM-YEM-01", 2024, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Period, ProjectPriority.High, Guid.NewGuid(), 1.5m));
    }

    [Fact]
    public void HappyPath_Submit_Approve_Start_Complete()
    {
        var p = New();
        p.Submit(Now); Assert.Equal(ProjectStatus.Proposal, p.Status);
        p.Approve(Actor, Now); Assert.Equal(ProjectStatus.Planned, p.Status);
        Assert.Equal(Actor, p.ApprovedByUserId);
        p.Start(Now); Assert.Equal(ProjectStatus.InProgress, p.Status);
        p.Complete(Now); Assert.Equal(ProjectStatus.Completed, p.Status);
        Assert.Single(p.DomainEvents.OfType<ProjectApprovedDomainEvent>());
        Assert.Single(p.DomainEvents.OfType<ProjectCompletedDomainEvent>());
    }

    [Fact]
    public void Reject_StampsReason_RaisesEvent()
    {
        var p = New(); p.Submit(Now);
        p.Reject(Actor, "incomplete budget", Now);
        Assert.Equal(ProjectStatus.Rejected, p.Status);
        Assert.Equal("incomplete budget", p.RejectionReason);
        var e = Assert.Single(p.DomainEvents.OfType<ProjectRejectedDomainEvent>());
        Assert.Equal("incomplete budget", e.Reason);
    }

    [Fact]
    public void Cancel_FromInProgress_Allowed()
    {
        var p = New(); p.Submit(Now); p.Approve(Actor, Now); p.Start(Now);
        p.Cancel(Actor, "donor withdrew", Now);
        Assert.Equal(ProjectStatus.Cancelled, p.Status);
        Assert.Equal("donor withdrew", p.CancellationReason);
    }

    [Fact]
    public void IllegalTransition_Throws_RaisesNoEvent()
    {
        var p = New(); // Draft
        Assert.Throws<BusinessRuleViolationException>(() => p.Approve(Actor, Now));
        Assert.Empty(p.DomainEvents.OfType<ProjectApprovedDomainEvent>());
    }

    [Fact]
    public void Cancel_FromCompleted_Rejected()
    {
        var p = New(); p.Submit(Now); p.Approve(Actor, Now); p.Start(Now); p.Complete(Now);
        Assert.Throws<BusinessRuleViolationException>(() => p.Cancel(Actor, "too late", Now));
    }

    [Fact]
    public void Period_StartAfterEnd_Rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            ProjectPeriod.Create(new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Period_NoEnd_IsOngoing()
    {
        var period = ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), null);

        Assert.Null(period.EndDate);
    }

    [Fact]
    public void IsOngoing_TrueWhenNoEnd_FalseWithEnd()
    {
        var p = New(); // has an end (Period)
        Assert.False(p.IsOngoing);

        p.SetPeriod(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), null);
        Assert.True(p.IsOngoing);
    }

    [Fact]
    public void SetPeriod_ChangesStartAndEnd()
    {
        var p = New();
        var start = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2027, 12, 1, 0, 0, 0, TimeSpan.Zero);

        p.SetPeriod(start, end);

        Assert.Equal(start, p.Period.StartDate);
        Assert.Equal(end, p.Period.EndDate);
    }

    [Fact]
    public void SetPeriod_EndBeforeStart_Throws()
    {
        var p = New();
        Assert.Throws<ArgumentException>(() =>
            p.SetPeriod(new(2027, 6, 1, 0, 0, 0, TimeSpan.Zero), new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Period_TryCreate_NullEnd_Succeeds()
    {
        var ok = ProjectPeriod.TryCreate(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), null, out var period);

        Assert.True(ok);
        Assert.NotNull(period);
        Assert.Null(period.EndDate);
    }

    // ── Health axis ───────────────────────────────────────────────────────────

    // Draft cannot be paused (floor is Proposal); Submit first to reach a live phase.
    private static ProjectAggregate Live()
    {
        var p = New();
        p.Submit(Now); // Proposal
        return p;
    }

    [Fact]
    public void Pause_StampsAudit_RaisesEvent()
    {
        var p = Live();
        p.ClearDomainEvents();

        p.Pause("donor froze funds", Actor, Now);

        Assert.True(p.IsPaused);
        Assert.Equal("donor froze funds", p.PauseReason);
        Assert.Equal(Actor, p.PausedByUserId);
        Assert.Equal(Now, p.PausedOnUtc);
        Assert.Equal(ProjectStatus.Proposal, p.Status);
        var e = Assert.Single(p.DomainEvents.OfType<ProjectPausedDomainEvent>());
        Assert.Equal("donor froze funds", e.Reason);
    }

    [Fact]
    public void Pause_NoReason_Succeeds_ReasonNull()
    {
        var p = Live();
        p.ClearDomainEvents();

        p.Pause(null, Actor, Now);

        Assert.True(p.IsPaused);
        Assert.Null(p.PauseReason);
        Assert.Contains(p.DomainEvents, e => e is ProjectPausedDomainEvent);
    }

    [Fact]
    public void Pause_OnDraft_Rejected()
    {
        var p = New(); // Draft
        Assert.Throws<BusinessRuleViolationException>(() => p.Pause("too early", Actor, Now));
    }

    [Fact]
    public void Pause_OnTerminal_Rejected()
    {
        var p = Live();
        p.Reject(Actor, "no", Now); // Rejected (terminal)
        Assert.Throws<BusinessRuleViolationException>(() => p.Pause("nope", Actor, Now));
    }

    [Fact]
    public void Pause_WhenAlreadyPaused_IsNoOp_RaisesNothing()
    {
        var p = Live();
        p.Pause("first", Actor, Now);
        p.ClearDomainEvents();

        p.Pause("second", Actor, Now);

        Assert.True(p.IsPaused);
        Assert.Equal("first", p.PauseReason);
        Assert.Empty(p.DomainEvents);
    }

    [Fact]
    public void Resume_ClearsAudit_RaisesEvent()
    {
        var p = Live();
        p.Pause("hold", Actor, Now);
        p.ClearDomainEvents();

        p.Resume(Now);

        Assert.False(p.IsPaused);
        Assert.Null(p.PauseReason);
        Assert.Null(p.PausedByUserId);
        Assert.Null(p.PausedOnUtc);
        Assert.Contains(p.DomainEvents, e => e is ProjectResumedDomainEvent);
    }

    [Fact]
    public void Resume_WhenNotPaused_IsNoOp_RaisesNothing()
    {
        var p = Live();
        p.ClearDomainEvents();

        p.Resume(Now);

        Assert.False(p.IsPaused);
        Assert.Empty(p.DomainEvents);
    }

    [Fact]
    public void AdvanceWhilePaused_IsBlocked()
    {
        var p = Live(); // Proposal
        p.Pause("frozen", Actor, Now);

        Assert.Throws<BusinessRuleViolationException>(() => p.Approve(Actor, Now));
    }

    [Fact]
    public void AbortWhilePaused_IsAllowed()
    {
        var p = Live();
        p.Pause("frozen", Actor, Now);

        p.Cancel(Actor, "donor withdrew", Now);

        Assert.Equal(ProjectStatus.Cancelled, p.Status);
    }

    [Fact]
    public void IsDelayed_WhilePaused_IsFalse()
    {
        var p = Live();
        p.Pause("frozen", Actor, Now);

        // End 2026-06-01 is past the query clock, but the pause freezes the delay.
        Assert.False(p.IsDelayed(new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDelayed_PastEnd_NonTerminal_IsTrue()
    {
        // Period ends 2026-06-01; ask well after.
        var p = New();

        Assert.True(p.IsDelayed(new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDelayed_BeforeEnd_IsFalse()
    {
        var p = New();

        Assert.False(p.IsDelayed(new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDelayed_PastEnd_ButTerminal_IsFalse()
    {
        var p = New();
        p.Submit(Now);
        p.Approve(Actor, Now);
        p.Start(Now);
        p.Complete(Now);

        Assert.False(p.IsDelayed(new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDelayed_OngoingProject_IsNeverDelayed()
    {
        var ongoing = ProjectAggregate.Create(
            "Ongoing", "2026-RAM-YEM-02", 2026, 2, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), null),
            ProjectPriority.High, Guid.NewGuid(), 1.5m);

        Assert.False(ongoing.IsDelayed(new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero)));
    }
}
