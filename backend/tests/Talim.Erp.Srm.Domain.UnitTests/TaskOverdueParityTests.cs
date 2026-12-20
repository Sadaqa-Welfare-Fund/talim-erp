using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The overdue rule is written twice — as <see cref="TaskItem.IsOverdue"/> for the read, and as
/// <see cref="TasksListSpecification.OverduePredicate"/> for the query, because EF cannot translate a method
/// call on the entity. This is the test that stops the two from drifting: it runs the same fixtures through
/// both and asserts they select exactly the same tasks.
/// <para>
/// Without it the duplication is a latent bug — a change to one path would ship a list that filters in tasks it
/// then reports as not overdue, or the reverse, and every other test in the suite would still pass.
/// </para>
/// </summary>
public class TaskOverdueParityTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset[] DueDates =
    [
        Now.AddYears(-1),
        Now.AddDays(-30),
        Now.AddHours(-1),
        Now.AddTicks(-1),
        Now,                    // the boundary — not overdue on either path
        Now.AddTicks(1),
        Now.AddHours(1),
        Now.AddDays(30),
        Now.AddYears(1),
    ];

    private static TaskItem At(DateTimeOffset dueAt) =>
        TaskItem.Create("Call", dueAt, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    [Fact]
    public void Both_paths_select_the_same_tasks()
    {
        var tasks = DueDates.Select(At).ToList();
        var predicate = TasksListSpecification.OverduePredicate(Now).Compile();

        var byMethod = tasks.Where(t => t.IsOverdue(Now)).Select(t => t.Id).ToList();
        var byPredicate = tasks.Where(predicate).Select(t => t.Id).ToList();

        Assert.Equal(byMethod, byPredicate);
    }

    /// <summary>Agreeing on an empty set would satisfy the test above while both paths were broken. Pin that
    /// the fixtures actually straddle the boundary.</summary>
    [Fact]
    public void The_fixtures_straddle_the_boundary()
    {
        var tasks = DueDates.Select(At).ToList();

        var overdue = tasks.Count(t => t.IsOverdue(Now));

        Assert.Equal(4, overdue);
        Assert.Equal(DueDates.Length - 4, tasks.Count - overdue);
    }

    [Theory]
    [MemberData(nameof(EveryDueDate))]
    public void Each_due_date_is_judged_identically(DateTimeOffset dueAt)
    {
        var task = At(dueAt);
        var predicate = TasksListSpecification.OverduePredicate(Now).Compile();

        Assert.Equal(task.IsOverdue(Now), predicate(task));
    }

    public static TheoryData<DateTimeOffset> EveryDueDate()
    {
        var data = new TheoryData<DateTimeOffset>();
        foreach (var dueAt in DueDates)
        {
            data.Add(dueAt);
        }

        return data;
    }

    /// <summary><see cref="TaskItem.Live"/> and the overdue rule both exclude the two terminal statuses, as two
    /// expressions (EF will not splice one predicate into another's tree). This holds them together: a past-due
    /// task is overdue exactly when it is live.</summary>
    [Fact]
    public void Live_agrees_with_the_overdue_rules_terminal_exclusion()
    {
        var pastDue = Now.AddDays(-1);
        var pending = At(pastDue);
        var started = At(pastDue);
        started.Start(Now);
        var completed = At(pastDue);
        completed.Start(Now);
        completed.Complete(Now);
        var cancelled = At(pastDue);
        cancelled.Cancel(null, null, Now);
        TaskItem[] tasks = [pending, started, completed, cancelled];
        var live = TaskItem.Live.Compile();

        Assert.Equal(tasks.Select(t => t.IsOverdue(Now)), tasks.Select(live));
        Assert.Equal(2, tasks.Count(live));
    }
}
