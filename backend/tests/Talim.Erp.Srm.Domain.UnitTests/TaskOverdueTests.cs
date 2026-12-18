using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The overdue rule as the aggregate evaluates it. Every state is reachable through the domain now that the
/// transitions exist, so nothing here has to reach for the stored column.
/// </summary>
public class TaskOverdueTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    private static TaskItem At(DateTimeOffset dueAt) =>
        TaskItem.Create("Call", dueAt, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    private static TaskItem PastDue() => At(Now.AddDays(-10));

    [Fact]
    public void A_past_due_pending_task_is_overdue()
    {
        Assert.True(At(Now.AddMinutes(-1)).IsOverdue(Now));
        Assert.True(At(Now.AddDays(-30)).IsOverdue(Now));
    }

    [Fact]
    public void A_past_due_in_progress_task_is_overdue()
    {
        var task = PastDue();
        task.Start(Now);

        Assert.True(task.IsOverdue(Now));
    }

    [Fact]
    public void A_future_task_is_not_overdue()
    {
        Assert.False(At(Now.AddMinutes(1)).IsOverdue(Now));
    }

    /// <summary>The boundary is strict: a task due at exactly this instant has not passed its due moment.</summary>
    [Fact]
    public void A_task_due_exactly_now_is_not_overdue()
    {
        Assert.False(At(Now).IsOverdue(Now));
    }

    /// <summary>The comparison is on the instant, not on the local wall clock: the same moment expressed in a
    /// different offset must answer the same way.</summary>
    [Fact]
    public void The_comparison_is_on_the_instant_not_the_offset()
    {
        var dueUtc = new DateTimeOffset(2026, 7, 27, 11, 0, 0, TimeSpan.Zero);
        var sameMomentElsewhere = new DateTimeOffset(2026, 7, 27, 14, 0, 0, TimeSpan.FromHours(3));

        Assert.Equal(At(dueUtc).IsOverdue(Now), At(sameMomentElsewhere).IsOverdue(Now));
    }

    // ── The terminal statuses ─────────────────────────────────────────────────
    // Reachable through the domain since the transitions landed. They used to be provable only by writing the
    // status column in a persistence test, which was the honest thing to do then and is not now.

    [Fact]
    public void A_completed_task_is_never_overdue()
    {
        var task = PastDue();
        task.Start(Now);
        task.Complete(Now);

        Assert.False(task.IsOverdue(Now));
    }

    [Fact]
    public void A_cancelled_task_is_never_overdue()
    {
        var task = PastDue();
        task.Cancel(null, null, Now);

        Assert.False(task.IsOverdue(Now));
    }

    // ── The divergence from Project.IsDelayed ─────────────────────────────────

    /// <summary>
    /// <strong>The test that guards the decision.</strong> <c>Project.IsDelayed</c> excludes a paused project —
    /// the pause freezes the clock. A block is not a pause: nobody chose it, and a task that is both blocked and
    /// late is the row the board most needs to show. Anyone "fixing" <c>IsOverdue</c> to mirror the project's
    /// rule breaks this, on both the read path and the query path.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_blocked_past_due_task_is_still_overdue(bool startFirst)
    {
        var task = PastDue();
        if (startFirst)
        {
            task.Start(Now);
        }

        task.Block("waiting on the partner", Guid.NewGuid(), Now);

        Assert.True(task.IsBlocked);
        Assert.True(task.IsOverdue(Now));
        Assert.True(TasksListSpecification.OverduePredicate(Now).Compile()(task));
    }

    /// <summary>The block only ever stopped the work, never the clock — so ending it terminally is what stops
    /// the task being overdue, not the unblock.</summary>
    [Fact]
    public void Cancelling_a_blocked_past_due_task_ends_its_overdue_state()
    {
        var task = PastDue();
        task.Block("waiting", null, Now);

        task.Cancel(null, null, Now);

        Assert.False(task.IsOverdue(Now));
    }
}
