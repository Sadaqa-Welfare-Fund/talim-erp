using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The reference filters combine their ids differently, and the difference is not a preference — it is the
// cardinality of the reference. Tags are many, so their ids AND (which task carries both). An assignee, a type
// and an owner are each one, so their ids OR; ANDing a scalar column is unsatisfiable and would empty every
// multi-value page. These pin both semantics, which is what makes the asymmetry a decision rather than an
// accident.
//
// Evaluated in memory: this proves the filter's meaning, not its SQL translation. Translation needs an EF
// configuration and a real database, and is covered by the persistence tests.
public class TasksListSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The Nth UTC day from the clock the fixtures share, as the filters now take them.</summary>
    private static DateOnly Day(int offset) => DateOnly.FromDateTime(Now.UtcDateTime).AddDays(offset);

    /// <summary>An instant at a given hour and minute of <see cref="Day"/> <paramref name="offset"/>. The
    /// window tests turn on the time-of-day, which is exactly what the filter's input no longer carries.</summary>
    private static DateTimeOffset At(int offset, int hour, int minute) =>
        new(Day(offset).ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);

    private static readonly Guid Urgent = Guid.NewGuid();
    private static readonly Guid FollowUp = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private static TaskItem Task(
        string title,
        DateTimeOffset? dueAt = null,
        Guid? assigneeUserId = null,
        Guid? taskTypeId = null,
        Guid[]? tagIds = null,
        Guid? partnerId = null,
        Guid? projectId = null,
        TaskItemPriority? priority = null)
    {
        // A task names exactly one owner, so a fixture that names none still needs one. A partner stands in
        // where the case under test is about something else — a fresh id each time, so it matches no filter.
        var task = TaskItem.Create(
            title, dueAt ?? Now.AddDays(1), Now, taskTypeId ?? Guid.NewGuid(), assigneeUserId ?? Guid.NewGuid(),
            priority ?? TaskItemPriority.Medium,
            partnerId: partnerId ?? (projectId is null ? Guid.NewGuid() : null),
            projectId: projectId);
        task.SetTags(tagIds);
        return task;
    }

    private static List<TaskItem> Apply(TasksListSpecification spec, params TaskItem[] source) =>
        spec.Evaluate(source).ToList();

    private static TasksListSpecification Spec(
        string? search = null,
        TaskItemStatus? status = null,
        TaskItemPriority? priority = null,
        bool? isBlocked = null,
        bool? overdueOnly = null,
        bool? liveOnly = null,
        Guid[]? assigneeUserIds = null,
        Guid[]? taskTypeIds = null,
        Guid[]? partnerIds = null,
        Guid[]? projectIds = null,
        Guid[]? tagIds = null,
        DateOnly? dueFrom = null,
        DateOnly? dueTo = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(search, status, priority, isBlocked, overdueOnly, liveOnly, Now, assigneeUserIds, taskTypeIds,
            partnerIds, null, projectIds, null, tagIds, dueFrom, dueTo, pageNumber, pageSize);

    // ── Tags AND ──────────────────────────────────────────────────────────────

    [Fact]
    public void TagFilter_TwoIds_ReturnsOnlyTasksCarryingBoth()
    {
        var both = Task("Both", tagIds: [Urgent, FollowUp]);
        var onlyOne = Task("OnlyOne", tagIds: [Urgent]);
        var neither = Task("Neither", tagIds: [Other]);

        var result = Apply(Spec(tagIds: [Urgent, FollowUp]), both, onlyOne, neither);

        // Every id added narrows: asking for two tags asks for a task carrying both.
        Assert.Equal("Both", Assert.Single(result).Title);
    }

    [Fact]
    public void TagFilter_SingleId_ReturnsEveryTaskCarryingIt()
    {
        var a = Task("A", tagIds: [Urgent, FollowUp]);
        var b = Task("B", tagIds: [Urgent]);
        var c = Task("C", tagIds: [Other]);

        var result = Apply(Spec(tagIds: [Urgent]), a, b, c);

        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, x => x.Title == "C");
    }

    // ── Scalar references OR ──────────────────────────────────────────────────

    [Fact]
    public void AssigneeFilter_TwoIds_ReturnsTasksOfEither()
    {
        var james = Guid.NewGuid();
        var zainab = Guid.NewGuid();
        var mine = Task("Mine", assigneeUserId: james);
        var theirs = Task("Theirs", assigneeUserId: zainab);
        var somebodyElse = Task("SomebodyElse", assigneeUserId: Guid.NewGuid());

        var result = Apply(Spec(assigneeUserIds: [james, zainab]), mine, theirs, somebodyElse);

        // Membership, not conjunction — a task has exactly one assignee, so ANDing would return nothing.
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, x => x.Title == "SomebodyElse");
    }

    [Fact]
    public void OwnerFilter_MatchesOnlyTheNamedOwner_AndSkipsUnattachedTasks()
    {
        var partnerId = Guid.NewGuid();
        var attached = Task("Attached", partnerId: partnerId);
        var elsewhere = Task("Elsewhere", partnerId: Guid.NewGuid());
        var unattached = Task("Unattached");

        var result = Apply(Spec(partnerIds: [partnerId]), attached, elsewhere, unattached);

        Assert.Equal("Attached", Assert.Single(result).Title);
    }

    /// <summary>A task attached to a project is not reachable by its project's partner id — the owner filters
    /// are direct-only, which is the accepted consequence of storing one owner rather than the whole context
    /// chain.</summary>
    [Fact]
    public void OwnerFilter_DoesNotReachThroughTheChain()
    {
        var partnerId = Guid.NewGuid();
        var viaProject = Task("ViaProject", projectId: Guid.NewGuid());

        var result = Apply(Spec(partnerIds: [partnerId]), viaProject);

        Assert.Empty(result);
    }

    // ── Search, dates, overdue, ordering ──────────────────────────────────────

    [Fact]
    public void Search_MatchesTheTitleCaseInsensitively()
    {
        var match = Task("Review partner application");
        var miss = Task("Call the contact");

        var result = Apply(Spec(search: "  PARTNER  "), match, miss);

        Assert.Equal("Review partner application", Assert.Single(result).Title);
    }

    [Fact]
    public void DueWindow_BoundsBothEnds()
    {
        var before = Task("Before", dueAt: Now.AddDays(-5));
        var inside = Task("Inside", dueAt: Now.AddDays(2));
        var after = Task("After", dueAt: Now.AddDays(20));

        var result = Apply(Spec(dueFrom: Day(0), dueTo: Day(10)), before, inside, after);

        Assert.Equal("Inside", Assert.Single(result).Title);
    }

    // The defect this window was rebuilt for. A caller asking for "due today" sends the same date on both
    // bounds; against the old `DueAt <= dueTo` that matched only 00:00:00.000, so a task due at any real hour
    // of the day was excluded and the page came back empty while looking like a working filter.
    [Fact]
    public void DueWindow_SingleDay_ReturnsTasksDueAtAnyHourOfIt()
    {
        var earlyThatDay = Task("Early", dueAt: At(0, 0, 1));
        var lateThatDay = Task("Late", dueAt: At(0, 23, 59));
        var nextDay = Task("NextDay", dueAt: At(1, 0, 0));

        var result = Apply(Spec(dueFrom: Day(0), dueTo: Day(0)), earlyThatDay, lateThatDay, nextDay);

        Assert.Equal(["Early", "Late"], result.Select(t => t.Title).Order());
    }

    // The other half of half-open: the instant the day after begins is outside a window ending on this day.
    [Fact]
    public void DueWindow_ExcludesTheFirstInstantOfTheFollowingDay()
    {
        var lastMoment = Task("LastMoment", dueAt: At(1, 0, 0).AddTicks(-1));
        var firstMomentAfter = Task("FirstMomentAfter", dueAt: At(1, 0, 0));

        var result = Apply(Spec(dueTo: Day(0)), lastMoment, firstMomentAfter);

        Assert.Equal("LastMoment", Assert.Single(result).Title);
    }

    // The lower bound covers its own day from the first instant, so a task due early on the `dueFrom` day is
    // inside the window rather than one tick before it.
    [Fact]
    public void DueWindow_LowerBoundIncludesItsOwnDayFromTheStart()
    {
        var dayBefore = Task("DayBefore", dueAt: At(0, 23, 59));
        var thatMorning = Task("ThatMorning", dueAt: At(1, 0, 0));

        var result = Apply(Spec(dueFrom: Day(1)), dayBefore, thatMorning);

        Assert.Equal("ThatMorning", Assert.Single(result).Title);
    }

    // ── Ordering ──────────────────────────────────────────────────────────────

    // Due dates collide constantly — work is routinely due at the close of the same day — so DueAt alone is
    // not a total order. Without the id tiebreak the rows below have no defined relative order and offset
    // paging can return one on two pages and another on none.
    [Fact]
    public void Ordering_TiesOnDueDateAreBrokenById()
    {
        var sameInstant = At(3, 17, 0);
        var a = Task("A", dueAt: sameInstant);
        var b = Task("B", dueAt: sameInstant);
        var c = Task("C", dueAt: sameInstant);

        var ordered = Apply(Spec(), a, b, c);

        Assert.Equal(new[] { a, b, c }.OrderBy(t => t.Id).Select(t => t.Title), ordered.Select(t => t.Title));
    }

    // The assertion that would have caught the defect: walk every page of a set whose rows all share the due
    // date, and each row must appear exactly once. Under a tying order a row can be returned on two pages
    // while another is returned on none, with both pages the right size and nothing to observe.
    [Fact]
    public void Paging_OverTasksSharingADueDate_ReturnsEachTaskExactlyOnce()
    {
        var sameInstant = At(3, 17, 0);
        var tasks = Enumerable.Range(0, 7).Select(i => Task($"T{i}", dueAt: sameInstant)).ToArray();

        const int pageSize = 3;
        var walked = Enumerable
            .Range(1, 3)
            .SelectMany(page => Apply(Spec(pageNumber: page, pageSize: pageSize), tasks))
            .Select(t => t.Id)
            .ToList();

        Assert.Equal(tasks.Length, walked.Count);
        Assert.Equal(tasks.Select(t => t.Id).OrderBy(id => id), walked.OrderBy(id => id));
    }

    [Fact]
    public void OverdueOnly_KeepsOnlyPastDueTasks()
    {
        var late = Task("Late", dueAt: Now.AddDays(-1));
        var soon = Task("Soon", dueAt: Now.AddDays(1));

        var result = Apply(Spec(overdueOnly: true), late, soon);

        Assert.Equal("Late", Assert.Single(result).Title);
    }

    [Fact]
    public void OverdueOnly_False_DoesNotFilter()
    {
        var late = Task("Late", dueAt: Now.AddDays(-1));
        var soon = Task("Soon", dueAt: Now.AddDays(1));

        var result = Apply(Spec(overdueOnly: false), late, soon);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void PriorityFilter_MatchesTheNamedPriority()
    {
        var urgent = Task("Urgent", priority: TaskItemPriority.Urgent);
        var low = Task("Low", priority: TaskItemPriority.Low);

        var result = Apply(Spec(priority: TaskItemPriority.Urgent), urgent, low);

        Assert.Equal("Urgent", Assert.Single(result).Title);
    }

    [Fact]
    public void Ordering_IsByDueDateAscending()
    {
        var third = Task("Third", dueAt: Now.AddDays(3));
        var first = Task("First", dueAt: Now.AddDays(1));
        var second = Task("Second", dueAt: Now.AddDays(2));

        var result = Apply(Spec(), third, first, second);

        Assert.Equal(["First", "Second", "Third"], result.Select(t => t.Title));
    }

    [Fact]
    public void EmptyIdSets_AreIgnoredRatherThanMatchingNothing()
    {
        var task = Task("Anything");

        var result = Apply(Spec(assigneeUserIds: [Guid.Empty], tagIds: [Guid.Empty]), task);

        Assert.Single(result);
    }

    // ── Owner kinds OR across each other ──────────────────────────────────────

    /// <summary>A task names exactly one owner, so ANDing a partner filter with a project filter asks for a task
    /// with two — unsatisfiable, and empty whatever the data. Naming two kinds means either.</summary>
    [Fact]
    public void OwnerFilter_TwoKinds_ReturnsTheUnion()
    {
        var partnerId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var onPartner = Task("On the partner", partnerId: partnerId);
        var onProject = Task("On the project", projectId: projectId);
        var elsewhere = Task("Elsewhere");

        var result = Apply(Spec(partnerIds: [partnerId], projectIds: [projectId]), onPartner, onProject, elsewhere);

        Assert.Equal(["On the partner", "On the project"], result.Select(t => t.Title).Order());
    }

    /// <summary>The regression guard: one kind alone answers exactly as it did before the kinds widened across
    /// each other.</summary>
    [Fact]
    public void OwnerFilter_OneKindAlone_IsUnchanged()
    {
        var partnerId = Guid.NewGuid();
        var onPartner = Task("On the partner", partnerId: partnerId);
        var onProject = Task("On the project", projectId: Guid.NewGuid());

        var result = Apply(Spec(partnerIds: [partnerId]), onPartner, onProject);

        Assert.Equal("On the partner", Assert.Single(result).Title);
    }

    /// <summary>The owner group ORs internally and ANDs with everything else — a status filter beside two owner
    /// kinds narrows the union rather than joining it.</summary>
    [Fact]
    public void AStatusFilter_NarrowsTheWidenedOwnerGroup()
    {
        var partnerId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var startedOnPartner = Task("Started on the partner", partnerId: partnerId);
        var startedOnProject = Task("Started on the project", projectId: projectId);
        var openOnPartner = Task("Open on the partner", partnerId: partnerId);
        startedOnPartner.Start(Now);
        startedOnProject.Start(Now);

        var result = Apply(
            Spec(status: TaskItemStatus.InProgress, partnerIds: [partnerId], projectIds: [projectId]),
            startedOnPartner, startedOnProject, openOnPartner);

        Assert.Equal(
            ["Started on the partner", "Started on the project"],
            result.Select(t => t.Title).Order());
    }

    /// <summary>Tags are a link table, so a task really can carry both — their conjunction is satisfiable and
    /// stays a conjunction while the owners widen around it. This is the pairing most at risk of being
    /// "made consistent" into a single semantic.</summary>
    [Fact]
    public void TagsKeepNarrowingWhileOwnersWiden()
    {
        var partnerId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var bothTagsOnPartner = Task("Both tags on the partner", tagIds: [Urgent, FollowUp], partnerId: partnerId);
        var bothTagsOnProject = Task("Both tags on the project", tagIds: [Urgent, FollowUp], projectId: projectId);
        var oneTagOnPartner = Task("One tag on the partner", tagIds: [Urgent], partnerId: partnerId);

        var result = Apply(
            Spec(partnerIds: [partnerId], projectIds: [projectId], tagIds: [Urgent, FollowUp]),
            bothTagsOnPartner, bothTagsOnProject, oneTagOnPartner);

        Assert.Equal(
            ["Both tags on the partner", "Both tags on the project"],
            result.Select(t => t.Title).Order());
    }

    // ── Live only ─────────────────────────────────────────────────────────────

    /// <summary>One task in each status: the fixture every live-filter case reads from.</summary>
    private static TaskItem[] OneOfEachStatus()
    {
        var pending = Task("Pending");
        var started = Task("Started");
        started.Start(Now);
        var completed = Task("Completed");
        completed.Start(Now);
        completed.Complete(Now);
        var cancelled = Task("Cancelled");
        cancelled.Cancel(Guid.NewGuid(), null, Now);
        return [pending, started, completed, cancelled];
    }

    [Fact]
    public void LiveOnly_KeepsPendingAndInProgress_AndDropsTheTerminalStatuses()
    {
        var result = Apply(Spec(liveOnly: true), OneOfEachStatus());

        Assert.Equal(["Pending", "Started"], result.Select(t => t.Title).Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void LiveOnly_AbsentOrFalse_DoesNotFilter(bool? liveOnly)
    {
        var result = Apply(Spec(liveOnly: liveOnly), OneOfEachStatus());

        Assert.Equal(4, result.Count);
    }

    /// <summary>A contradictory question has an empty answer, not an error.</summary>
    [Fact]
    public void LiveOnly_WithATerminalStatus_MatchesNothing()
    {
        var result = Apply(Spec(liveOnly: true, status: TaskItemStatus.Completed), OneOfEachStatus());

        Assert.Empty(result);
    }

    [Fact]
    public void LiveOnly_WithOverdueOnly_EqualsOverdueOnlyAlone()
    {
        var pastPending = Task("Past pending", dueAt: Now.AddDays(-2));
        var pastCompleted = Task("Past completed", dueAt: Now.AddDays(-1));
        pastCompleted.Start(Now);
        pastCompleted.Complete(Now);
        var future = Task("Future", dueAt: Now.AddDays(3));
        TaskItem[] source = [pastPending, pastCompleted, future];

        var both = Apply(Spec(liveOnly: true, overdueOnly: true), source).Select(t => t.Id);
        var overdueAlone = Apply(Spec(overdueOnly: true), source).Select(t => t.Id);

        Assert.Equal(overdueAlone, both);
    }

    /// <summary>The combination the personal dashboard reproduces: live, one assignee, one day.</summary>
    [Fact]
    public void LiveOnly_NarrowsAnAssigneesSingleDayWindow()
    {
        var me = Guid.NewGuid();
        var open = Task("Open today", dueAt: At(1, 9, 0), assigneeUserId: me);
        var done = Task("Done today", dueAt: At(1, 10, 0), assigneeUserId: me);
        done.Start(Now);
        done.Complete(Now);
        var someoneElse = Task("Someone else today", dueAt: At(1, 11, 0));

        var result = Apply(
            Spec(liveOnly: true, assigneeUserIds: [me], dueFrom: Day(1), dueTo: Day(1)),
            open, done, someoneElse);

        Assert.Equal("Open today", Assert.Single(result).Title);
    }
}
