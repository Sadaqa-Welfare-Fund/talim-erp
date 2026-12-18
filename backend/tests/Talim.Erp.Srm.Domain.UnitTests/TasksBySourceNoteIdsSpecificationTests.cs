using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

// Evaluated in memory, and here that is the point rather than a convenience. The criteria's null guard reads as
// redundant against the database — `NULL IN (…)` is never true, so SQL drops those rows unaided — and the guard
// exists for this path, where `.Value` on a null throws instead of answering false. A test that only ever saw
// rows carrying a source note would pass with the guard removed and say nothing.
public class TasksBySourceNoteIdsSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 12, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A task owned by a partner, optionally provoked by a note.</summary>
    private static TaskItem Task(Guid? sourceNoteId = null) => TaskItem.Create(
        "Chase the border refusal",
        Now.AddDays(1),
        Now,
        taskTypeId: Guid.NewGuid(),
        assigneeUserId: Guid.NewGuid(),
        TaskItemPriority.Medium,
        partnerId: Guid.NewGuid(),
        sourceNoteId: sourceNoteId);

    private static List<TaskItem> Evaluate(IEnumerable<Guid> noteIds, params TaskItem[] source) =>
        [.. new TasksBySourceNoteIdsSpecification(noteIds).Evaluate(source)];

    /// <summary>
    /// The regression guard for the criteria's null check. A task written by <c>POST /api/tasks</c> carries no
    /// source note, so any realistic page holds one, and dropping the guard turns this from an empty result
    /// into <c>InvalidOperationException: Nullable object must have a value</c>.
    /// </summary>
    [Fact]
    public void ATaskWithNoSourceNote_IsSkippedRatherThanThrowing()
    {
        var matched = Evaluate([Guid.NewGuid()], Task(), Task());

        Assert.Empty(matched);
    }

    [Fact]
    public void OnlyTheTasksTheNamedNotesCaused_Match()
    {
        var wanted = Guid.NewGuid();
        var caused = Task(wanted);

        // Beside it: one caused by a note nobody asked about, and one caused by no note at all — the two ways a
        // row can fail to match, which the guard has to tell apart from each other.
        var matched = Evaluate([wanted], caused, Task(Guid.NewGuid()), Task());

        Assert.Equal([caused.Id], matched.Select(t => t.Id));
    }

    /// <summary>Asking for nothing matches nothing, and still does not stumble over the unprovoked rows.</summary>
    [Fact]
    public void NoNoteIds_MatchNothing()
    {
        Assert.Empty(Evaluate([], Task(Guid.NewGuid()), Task()));
    }
}
