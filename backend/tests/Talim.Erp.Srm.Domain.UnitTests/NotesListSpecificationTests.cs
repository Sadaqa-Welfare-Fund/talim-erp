using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

// Every reference filter here is over a scalar column — a note has one author and at most one owner — so the
// ids OR. There is no link table on this aggregate, so the AND case TasksListSpecification carries for tags has
// no counterpart; pinning the OR semantics is what keeps somebody from copying the wrong half of that file.
//
// Evaluated in memory: this proves the filter's meaning, not its SQL translation. Translation, and everything
// that depends on the audit interceptor stamping CreatedOnUtc — the ordering and the written-date window — is
// covered by NotePersistenceTests against a real database, where those values exist.
public class NotesListSpecificationTests
{
    private static Note Note_(
        string body,
        Guid? authorUserId = null,
        Guid? partnerId = null,
        Guid? projectId = null,
        Guid? taskId = null) =>
        // A note names exactly one owner, so a fixture that names none still needs one. A partner stands in
        // where the case under test is about something else — a fresh id each time, so it matches no filter.
        Note.Create(
            body,
            authorUserId ?? Guid.NewGuid(),
            partnerId: partnerId ?? (projectId is null && taskId is null ? Guid.NewGuid() : null),
            projectId: projectId,
            taskId: taskId);

    private static List<Note> Apply(NotesListSpecification spec, params Note[] source) =>
        spec.Evaluate(source).ToList();

    private static NotesListSpecification Spec(
        string? search = null,
        Guid[]? authorUserIds = null,
        Guid[]? partnerIds = null,
        Guid[]? projectIds = null,
        Guid[]? taskIds = null,
        DateOnly? createdFrom = null,
        DateOnly? createdTo = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(search, authorUserIds, partnerIds, null, projectIds, null, taskIds,
            createdFrom, createdTo, pageNumber, pageSize);

    // ── Scalar references OR ──────────────────────────────────────────────────

    [Fact]
    public void AuthorFilter_TwoIds_ReturnsNotesOfEither()
    {
        var james = Guid.NewGuid();
        var zainab = Guid.NewGuid();
        var mine = Note_("Mine", authorUserId: james);
        var theirs = Note_("Theirs", authorUserId: zainab);
        var somebodyElse = Note_("SomebodyElse", authorUserId: Guid.NewGuid());

        var result = Apply(Spec(authorUserIds: [james, zainab]), mine, theirs, somebodyElse);

        // Membership, not conjunction — a note has exactly one author, so ANDing would return nothing.
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, n => n.Body == "SomebodyElse");
    }

    [Fact]
    public void OwnerFilter_MatchesOnlyTheNamedOwner_AndSkipsUnattachedNotes()
    {
        var partnerId = Guid.NewGuid();
        var attached = Note_("Attached", partnerId: partnerId);
        var elsewhere = Note_("Elsewhere", partnerId: Guid.NewGuid());
        var unattached = Note_("Unattached");

        var result = Apply(Spec(partnerIds: [partnerId]), attached, elsewhere, unattached);

        Assert.Equal("Attached", Assert.Single(result).Body);
    }

    /// <summary>A note written against a project is not reachable by its project's partner id — the owner
    /// filters are direct-only, the same accepted consequence of storing one owner that a task carries.</summary>
    [Fact]
    public void OwnerFilter_DoesNotReachThroughTheChain()
    {
        var viaProject = Note_("ViaProject", projectId: Guid.NewGuid());

        var result = Apply(Spec(partnerIds: [Guid.NewGuid()]), viaProject);

        Assert.Empty(result);
    }

    // ── Search ────────────────────────────────────────────────────────────────

    [Fact]
    public void Search_MatchesTheBodyCaseInsensitively()
    {
        var match = Note_("The PARTNER asked for an extension");
        var miss = Note_("Called the contact");

        var result = Apply(Spec(search: "  partner  "), match, miss);

        Assert.Equal("The PARTNER asked for an extension", Assert.Single(result).Body);
    }

    // ── The written-date window ───────────────────────────────────────────────
    //
    // CreatedOnUtc is stamped by the audit interceptor on save, so an unsaved fixture carries default(DateTimeOffset).
    // That is enough to prove each bound reads the right column in the right direction; that the window bounds
    // real timestamps is NotePersistenceTests' job.

    [Fact]
    public void CreatedFrom_ExcludesNotesWrittenBeforeIt()
    {
        var note = Note_("Anything");

        Assert.Empty(Apply(Spec(createdFrom: DateOnly.FromDateTime(DateTime.UtcNow)), note));
    }

    [Fact]
    public void CreatedTo_KeepsNotesWrittenBeforeIt()
    {
        var note = Note_("Anything");

        Assert.Single(Apply(Spec(createdTo: DateOnly.FromDateTime(DateTime.UtcNow)), note));
    }

    // ── The task owner ────────────────────────────────────────────────────────

    [Fact]
    public void TaskFilter_ReturnsOnlyNotesOwnedByThatTask()
    {
        var taskId = Guid.NewGuid();
        var onTheTask = Note_("On the task", taskId: taskId);
        var onAnother = Note_("On another task", taskId: Guid.NewGuid());
        var unowned = Note_("General");

        var result = Apply(Spec(taskIds: [taskId]), onTheTask, onAnother, unowned);

        Assert.Equal("On the task", Assert.Single(result).Body);
    }

    [Fact]
    public void TaskFilter_TwoIds_ReturnsNotesOfEither()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var a = Note_("A", taskId: first);
        var b = Note_("B", taskId: second);
        var c = Note_("C", taskId: Guid.NewGuid());

        var result = Apply(Spec(taskIds: [first, second]), a, b, c);

        // Membership, not conjunction — a note has exactly one task, so ANDing would return nothing.
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, n => n.Body == "C");
    }

    /// <summary>
    /// The case that proves the reference is stored rather than derived. A task carries its own partner, so a
    /// note on that task is *about* work that belongs to the partner — but it names the task, and the partner
    /// filter asks a different question. If this ever starts passing, someone has taught the read to walk the
    /// chain, which is a decision, not a bug fix.
    /// </summary>
    [Fact]
    public void ANoteOnATask_IsNotReturnedByTheTasksPartnerFilter()
    {
        var partnerId = Guid.NewGuid();
        var onTheTask = Note_("On the task", taskId: Guid.NewGuid());
        var onThePartner = Note_("On the partner", partnerId: partnerId);

        var result = Apply(Spec(partnerIds: [partnerId]), onTheTask, onThePartner);

        Assert.Equal("On the partner", Assert.Single(result).Body);
    }

    // ── Owner kinds OR across each other ──────────────────────────────────────

    /// <summary>A note names exactly one owner, so ANDing a partner filter with a task filter asks for a note
    /// with two — unsatisfiable, and empty whatever the data. Naming two kinds means either.</summary>
    [Fact]
    public void OwnerFilter_TwoKinds_ReturnsTheUnion()
    {
        var partnerId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var onPartner = Note_("On the partner", partnerId: partnerId);
        var onTask = Note_("On the task", taskId: taskId);
        var elsewhere = Note_("Elsewhere");

        var result = Apply(Spec(partnerIds: [partnerId], taskIds: [taskId]), onPartner, onTask, elsewhere);

        Assert.Equal(["On the partner", "On the task"], result.Select(n => n.Body).Order());
    }

    [Fact]
    public void OwnerFilter_ThreeKinds_WidenTheSameWay()
    {
        var partnerId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var onPartner = Note_("On the partner", partnerId: partnerId);
        var onProject = Note_("On the project", projectId: projectId);
        var onTask = Note_("On the task", taskId: taskId);
        var elsewhere = Note_("Elsewhere");

        var result = Apply(
            Spec(partnerIds: [partnerId], projectIds: [projectId], taskIds: [taskId]),
            onPartner, onProject, onTask, elsewhere);

        Assert.Equal(
            ["On the partner", "On the project", "On the task"],
            result.Select(n => n.Body).Order());
    }

    /// <summary>The regression guard: one kind alone answers exactly as it did before the kinds widened across
    /// each other.</summary>
    [Fact]
    public void OwnerFilter_OneKindAlone_IsUnchanged()
    {
        var partnerId = Guid.NewGuid();
        var onPartner = Note_("On the partner", partnerId: partnerId);
        var onProject = Note_("On the project", projectId: Guid.NewGuid());

        var result = Apply(Spec(partnerIds: [partnerId]), onPartner, onProject);

        Assert.Equal("On the partner", Assert.Single(result).Body);
    }

    /// <summary>The owner group ORs internally and ANDs with everything else. An author filter beside two owner
    /// kinds narrows the union rather than joining it.</summary>
    [Fact]
    public void TheAuthorFilter_NarrowsTheWidenedOwnerGroup()
    {
        var partnerId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var amina = Guid.NewGuid();
        var hersOnPartner = Note_("Hers on the partner", authorUserId: amina, partnerId: partnerId);
        var hersOnTask = Note_("Hers on the task", authorUserId: amina, taskId: taskId);
        var hisOnPartner = Note_("His on the partner", partnerId: partnerId);

        var result = Apply(
            Spec(authorUserIds: [amina], partnerIds: [partnerId], taskIds: [taskId]),
            hersOnPartner, hersOnTask, hisOnPartner);

        Assert.Equal(["Hers on the partner", "Hers on the task"], result.Select(n => n.Body).Order());
    }

    /// <summary>
    /// The boundary most at risk of being widened by accident here. Widening spans the kinds the caller NAMED;
    /// it does not walk the ownership chain. A note owned by a task is still not reachable through that task's
    /// partner, even when the partner is one of the kinds named — the note's owner is the task, and only the
    /// task filter can name it. `note-api` states this deliberately.
    /// </summary>
    [Fact]
    public void WideningAcrossKinds_DoesNotReachThroughTheChain()
    {
        var partnerId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var onATaskOfThatPartner = Note_("On a task", taskId: Guid.NewGuid());
        var onTheProject = Note_("On the project", projectId: projectId);

        var result = Apply(Spec(partnerIds: [partnerId], projectIds: [projectId]), onATaskOfThatPartner, onTheProject);

        Assert.Equal("On the project", Assert.Single(result).Body);
    }

    // ── Empty ids ─────────────────────────────────────────────────────────────

    [Fact]
    public void EmptyIdSets_AreIgnoredRatherThanMatchingNothing()
    {
        var note = Note_("Anything");

        var result = Apply(Spec(authorUserIds: [Guid.Empty], partnerIds: [Guid.Empty]), note);

        Assert.Single(result);
    }

    /// <summary>Nothing here mentions retraction: the global soft-delete filter is what excludes a retracted
    /// note, and this spec must never restate or opt out of it. Evaluating in memory bypasses that filter, which
    /// is why the real proof lives in NoteSoftDeleteTests.</summary>
    [Fact]
    public void NoFilter_ReturnsEveryNote()
    {
        var result = Apply(Spec(), Note_("One"), Note_("Two"));

        Assert.Equal(2, result.Count);
    }

    // ── Attachments ──────────────────────────────────────────────────────────

    /// <summary>The list returns each note whole, attachments included; two collections in one query would
    /// multiply rows, so the read splits.</summary>
    [Fact]
    public void The_list_includes_documents_and_splits_the_query()
    {
        var spec = Spec();

        Assert.Contains(spec.IncludeExpressions, i => i.LambdaExpression.Body.ToString().Contains(nameof(Note.Documents)));
        Assert.True(spec.AsSplitQuery);
    }
}
