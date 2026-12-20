using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The status axis: every legal move lands its target and stamps its audit, every illegal one is refused and
/// changes nothing, and both terminals are terminal.
/// </summary>
public class TaskItemTransitionTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Due = Now.AddDays(5);

    private static TaskItem Pending() =>
        TaskItem.Create("Call", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    private static TaskItem InProgress()
    {
        var task = Pending();
        task.Start(Now);
        return task;
    }

    private static TaskItem Completed()
    {
        var task = InProgress();
        task.Complete(Now);
        return task;
    }

    private static TaskItem Cancelled()
    {
        var task = Pending();
        task.Cancel(null, null, Now);
        return task;
    }

    // ── Start ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Start_MovesPendingToInProgress()
    {
        var task = Pending();

        task.Start(Now);

        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    [Fact]
    public void Start_FromAnythingElse_IsRefused()
    {
        Assert.Throws<BusinessRuleViolationException>(() => InProgress().Start(Now));
        Assert.Throws<BusinessRuleViolationException>(() => Completed().Start(Now));
        Assert.Throws<BusinessRuleViolationException>(() => Cancelled().Start(Now));
    }

    // ── Complete ──────────────────────────────────────────────────────────────

    [Fact]
    public void Complete_MovesInProgressToCompleted_AndStampsWhen()
    {
        var task = InProgress();

        task.Complete(Now);

        Assert.Equal(TaskItemStatus.Completed, task.Status);
        Assert.Equal(Now, task.CompletedOnUtc);
    }

    [Fact]
    public void Complete_FromAnythingElse_IsRefused()
    {
        Assert.Throws<BusinessRuleViolationException>(() => Pending().Complete(Now));
        Assert.Throws<BusinessRuleViolationException>(() => Completed().Complete(Now));
        Assert.Throws<BusinessRuleViolationException>(() => Cancelled().Complete(Now));
    }

    // ── Cancel ────────────────────────────────────────────────────────────────

    [Fact]
    public void Cancel_IsLegalFromBothLiveStatuses_AndStampsItsAudit()
    {
        var actor = Guid.NewGuid();

        var fromPending = Pending();
        fromPending.Cancel(actor, "  no longer needed  ", Now);

        Assert.Equal(TaskItemStatus.Cancelled, fromPending.Status);
        Assert.Equal("no longer needed", fromPending.CancellationReason);
        Assert.Equal(actor, fromPending.CancelledByUserId);
        Assert.Equal(Now, fromPending.CancelledOnUtc);

        var fromInProgress = InProgress();
        fromInProgress.Cancel(actor, null, Now);

        Assert.Equal(TaskItemStatus.Cancelled, fromInProgress.Status);
    }

    [Fact]
    public void Cancel_WithoutAReason_RecordsNone()
    {
        var task = Pending();

        task.Cancel(null, "   ", Now);

        Assert.Null(task.CancellationReason);
    }

    [Fact]
    public void Cancel_FromATerminalStatus_IsRefused()
    {
        Assert.Throws<BusinessRuleViolationException>(() => Completed().Cancel(null, null, Now));
        Assert.Throws<BusinessRuleViolationException>(() => Cancelled().Cancel(null, null, Now));
    }

    /// <summary>Terminal means terminal: nothing reopens a finished task, which is why there is no transition
    /// back and no test asking for one.</summary>
    [Fact]
    public void ARefusedTransitionLeavesTheTaskUntouched()
    {
        var task = Completed();
        var completedAt = task.CompletedOnUtc;

        Assert.Throws<BusinessRuleViolationException>(() => task.Start(Now.AddDays(1)));

        Assert.Equal(TaskItemStatus.Completed, task.Status);
        Assert.Equal(completedAt, task.CompletedOnUtc);
    }

    // ── Events ────────────────────────────────────────────────────────────────

    [Fact]
    public void Create_RaisesTheCreatedEvent()
    {
        var task = Pending();

        var created = Assert.Single(task.DomainEvents.OfType<TaskCreatedDomainEvent>());
        Assert.Equal(task.Id, created.TaskId);
        Assert.Equal(Now, created.OccurredOnUtc);

        // The event describes the task without a handler having to load it back. The assignee is what makes
        // this event notifiable at all; the title is what lets a notification name the task.
        Assert.Equal(task.AssigneeUserId, created.AssigneeUserId);
        Assert.Equal(task.Title, created.Title);
    }

    [Fact]
    public void EachTransitionRaisesItsOwnEvent()
    {
        var task = Pending();
        task.Start(Now);
        Assert.Single(task.DomainEvents.OfType<TaskStartedDomainEvent>());

        task.Complete(Now);
        Assert.Single(task.DomainEvents.OfType<TaskCompletedDomainEvent>());
    }

    [Fact]
    public void TheCancellationEventCarriesItsActorAndReason()
    {
        var actor = Guid.NewGuid();
        var task = Pending();

        task.Cancel(actor, "duplicate", Now);

        var cancelled = Assert.Single(task.DomainEvents.OfType<TaskCancelledDomainEvent>());
        Assert.Equal(actor, cancelled.CancelledByUserId);
        Assert.Equal("duplicate", cancelled.Reason);
    }

    /// <summary>A refused move announces nothing — the guard runs before the state change, and the event after
    /// it.</summary>
    [Fact]
    public void ARefusedTransitionRaisesNothing()
    {
        var task = Pending();
        var before = task.DomainEvents.Count;

        Assert.Throws<BusinessRuleViolationException>(() => task.Complete(Now));

        Assert.Equal(before, task.DomainEvents.Count);
    }
}
