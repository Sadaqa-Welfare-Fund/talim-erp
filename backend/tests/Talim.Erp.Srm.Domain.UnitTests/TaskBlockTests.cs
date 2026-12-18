using System.Reflection;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The block axis, and the ways it is deliberately not a status: it does not move the task, it does not stop
/// the overdue clock, and it does not stop a cancellation.
/// </summary>
public class TaskBlockTests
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

    [Fact]
    public void Block_IsLegalInBothLivePhases_AndRecordsItsDetail()
    {
        var actor = Guid.NewGuid();

        foreach (var task in new[] { Pending(), InProgress() })
        {
            var statusBefore = task.Status;

            task.Block("  waiting on partner docs  ", actor, Now);

            Assert.True(task.IsBlocked);
            Assert.Equal("waiting on partner docs", task.BlockReason);
            Assert.Equal(actor, task.BlockedByUserId);
            Assert.Equal(Now, task.BlockedOnUtc);

            // The whole point of the axis: the status is exactly where it was.
            Assert.Equal(statusBefore, task.Status);
        }
    }

    [Fact]
    public void Block_InATerminalStatus_IsRefused()
    {
        var completed = InProgress();
        completed.Complete(Now);

        var cancelled = Pending();
        cancelled.Cancel(null, null, Now);

        Assert.Throws<BusinessRuleViolationException>(() => completed.Block(null, null, Now));
        Assert.Throws<BusinessRuleViolationException>(() => cancelled.Block(null, null, Now));
    }

    [Fact]
    public void Unblock_ClearsEveryDetail_AndLeavesTheStatus()
    {
        var task = InProgress();
        task.Block("waiting", Guid.NewGuid(), Now);

        task.Unblock(Now.AddHours(1));

        Assert.False(task.IsBlocked);
        Assert.Null(task.BlockReason);
        Assert.Null(task.BlockedByUserId);
        Assert.Null(task.BlockedOnUtc);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    /// <summary>Blocking a task that is already blocked is the state the caller already wants: it succeeds,
    /// keeps the original block's detail, and announces nothing.</summary>
    [Fact]
    public void Block_IsIdempotent_AndDoesNotOverwriteTheOriginal()
    {
        var firstActor = Guid.NewGuid();
        var task = Pending();
        task.Block("first reason", firstActor, Now);
        var eventsAfterFirst = task.DomainEvents.Count;

        task.Block("second reason", Guid.NewGuid(), Now.AddHours(1));

        Assert.Equal("first reason", task.BlockReason);
        Assert.Equal(firstActor, task.BlockedByUserId);
        Assert.Equal(Now, task.BlockedOnUtc);
        Assert.Equal(eventsAfterFirst, task.DomainEvents.Count);
    }

    [Fact]
    public void Unblock_IsIdempotent_AndAnnouncesNothingWhenNotBlocked()
    {
        var task = Pending();
        var before = task.DomainEvents.Count;

        task.Unblock(Now);

        Assert.False(task.IsBlocked);
        Assert.Equal(before, task.DomainEvents.Count);
    }

    /// <summary>Idempotency is answered before the phase bound, so asking to unblock a finished task that is not
    /// blocked is the state the caller already wants — not a violation. The same ordering `Project.Resume`
    /// documents.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unblock_WhenNotBlocked_IsANoOpEvenOnATerminalTask(bool completed)
    {
        var task = InProgress();
        if (completed)
        {
            task.Complete(Now);
        }
        else
        {
            task.Cancel(null, null, Now);
        }

        var before = task.DomainEvents.Count;

        task.Unblock(Now);

        Assert.Equal(before, task.DomainEvents.Count);
    }

    /// <summary>
    /// The state is unreachable through the transitions — `Cancel` calls `EndBlock` and `Complete` refuses while
    /// blocked — which is the point: the guard covers the case they stop producing. Building it directly is the
    /// only way to exercise it, and reaching it through the public surface would be asserting a bug exists.
    /// <para>
    /// Without the guard, the only thing preventing an unblock event on a finished task is that `IsBlocked`
    /// happens to be false — a property of today's transitions, not a rule. `Project.Resume` carries the same
    /// guard and `ProjectPauseTerminalizationTests` the same test, for the same reason.
    /// </para>
    /// </summary>
    [Fact]
    public void Unblock_OnATerminalTaskThatIsSomehowBlocked_IsRejected()
    {
        var task = Pending();
        task.Cancel(null, "abandoned", Now);
        ForceBlocked(task);

        Assert.Throws<BusinessRuleViolationException>(() => task.Unblock(Now));
        Assert.True(task.IsBlocked);
        Assert.DoesNotContain(task.DomainEvents, e => e is TaskUnblockedDomainEvent);
    }

    /// <summary>Sets the block flag behind the transitions, to reconstruct a state they cannot produce.</summary>
    private static void ForceBlocked(TaskItem task) =>
        typeof(TaskItem)
            .GetProperty(nameof(TaskItem.IsBlocked), BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(task, true);

    // ── What a block does and does not stop ───────────────────────────────────

    [Fact]
    public void ABlockedTaskCannotStartOrComplete()
    {
        var pending = Pending();
        pending.Block(null, null, Now);
        Assert.Throws<BusinessRuleViolationException>(() => pending.Start(Now));

        var inProgress = InProgress();
        inProgress.Block(null, null, Now);
        Assert.Throws<BusinessRuleViolationException>(() => inProgress.Complete(Now));
    }

    /// <summary>Refusing this would leave an impediment as the only way to strand a task forever.</summary>
    [Fact]
    public void ABlockedTaskCanStillBeCancelled_AndTheCancellationClearsTheBlock()
    {
        var task = InProgress();
        task.Block("waiting", Guid.NewGuid(), Now);

        task.Cancel(null, "abandoned", Now.AddHours(1));

        Assert.Equal(TaskItemStatus.Cancelled, task.Status);
        Assert.False(task.IsBlocked);
        Assert.Null(task.BlockReason);
    }

    [Fact]
    public void BlockAndUnblockRaiseTheirEvents()
    {
        var actor = Guid.NewGuid();
        var task = Pending();

        task.Block("waiting", actor, Now);
        var blocked = Assert.Single(task.DomainEvents.OfType<TaskBlockedDomainEvent>());
        Assert.Equal(actor, blocked.BlockedByUserId);
        Assert.Equal("waiting", blocked.Reason);

        task.Unblock(Now.AddHours(1));
        Assert.Single(task.DomainEvents.OfType<TaskUnblockedDomainEvent>());
    }
}
