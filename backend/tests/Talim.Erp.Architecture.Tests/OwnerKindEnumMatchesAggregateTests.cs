using System.Reflection;
using Ardalis.SmartEnum;
using Talim.Erp.Srm.Domain.Documents.Enums;
using Talim.Erp.Srm.Domain.Notes.Enums;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using DocumentAggregate = Talim.Erp.Srm.Domain.Documents.Aggregates.Document;
using NoteAggregate = Talim.Erp.Srm.Domain.Notes.Aggregates.Note;
using TaskAggregate = Talim.Erp.Srm.Domain.Tasks.Aggregates.TaskItem;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for the derived owner-kind axes. Three aggregates hang off "exactly one of these things", and
/// each publishes a statistics partition over the kind, seeded from a SmartEnum that persists nothing.
/// <para>
/// The enums are deliberately not shared — two modules whose owner sets are equal today are equal by coincidence
/// of what the system currently allows, and a shared enum would make one publish a permanently-empty bucket the
/// day the sets diverge. What that decision leaves exposed is <b>drift from the model</b>: an aggregate gains a
/// sixth nullable owner column, the enum does not, and the repository's <c>CASE</c> quietly funnels those rows
/// into its last branch. The partition stops summing to <c>total</c>, nothing throws, and the numbers stay
/// plausible.
/// </para>
/// <para>
/// So the enum is checked against the columns rather than against the other enums: each aggregate's nullable
/// owner references must have one member each, and no member may name a reference the aggregate does not hold.
/// </para>
/// </summary>
public class OwnerKindEnumMatchesAggregateTests
{
    /// <summary>
    /// The owner references an aggregate declares: nullable Guid properties named <c>SomethingId</c>, excluding
    /// user references.
    /// <para>
    /// The exclusion is not a convenience. A nullable user reference on these aggregates is an <b>actor stamp</b>
    /// — who blocked this task, who cancelled it — recorded when a transition happens and absent until then. An
    /// owner is what the record hangs off, and the aggregate requires exactly one. Both are nullable Guids and
    /// only the name tells them apart, which is why this rule is written down rather than inferred: the first
    /// version of this test counted <c>BlockedByUserId</c> as an owner and failed, correctly.
    /// </para>
    /// <para>
    /// Catalogue references need no exclusion — <c>DocumentTypeId</c>, <c>TaskTypeId</c> and the rest are not
    /// nullable. A nullable non-owner, non-user reference arriving one day <em>should</em> fail this test, so the
    /// decision about what it is gets made explicitly rather than absorbed.
    /// </para>
    /// <para>
    /// That last sentence has since been collected on, which is what <see cref="Provenance"/> below records.
    /// </para>
    /// </summary>
    private static string[] OwnerNames<TAggregate>() =>
        [.. typeof(TAggregate)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(Guid?)
                && p.Name.EndsWith("Id", StringComparison.Ordinal)
                && !p.Name.EndsWith("UserId", StringComparison.Ordinal)
                && !Provenance.Contains(p.Name))
            .Select(p => p.Name[..^"Id".Length])
            .OrderBy(name => name, StringComparer.Ordinal)];

    /// <summary>
    /// Nullable references that record <b>why a record exists</b> rather than <b>what it hangs off</b>.
    /// <para>
    /// This test predicted its own first exception — "a nullable non-owner, non-user reference arriving one day
    /// <em>should</em> fail this test" — and <c>TaskItem.SourceNoteId</c> is it. The prediction held exactly:
    /// adding it turned this red, and the decision about what it is had to be made here rather than absorbed by
    /// a scan that would have published a phantom <c>SourceNote</c> bucket in the task statistics.
    /// </para>
    /// <para>
    /// The distinction is the same one the <c>UserId</c> exclusion draws, from a third direction. An owner is
    /// what the record is <em>about</em>, and the aggregate requires exactly one. An actor stamp is <em>who
    /// acted</em>. Provenance is <em>what caused this to exist</em> — a task created by a note write names that
    /// note, and it does so on top of naming exactly one owner, not instead of it.
    /// </para>
    /// <para>
    /// A LIST OF EXACT NAMES rather than a suffix or prefix convention. Three entries would justify a rule; one
    /// would justify inventing a naming scheme to make the rule look principled, and a scheme invented for a
    /// single case is how the next reference gets a misleading name to satisfy it. Every addition here should
    /// cost a paragraph.
    /// </para>
    /// </summary>
    private static readonly HashSet<string> Provenance = ["SourceNoteId"];

    private static string[] MemberNames<TEnum>()
        where TEnum : SmartEnum<TEnum> =>
        [.. SmartEnum<TEnum>.List.Select(member => member.Name).OrderBy(name => name, StringComparer.Ordinal)];

    [Fact]
    public void Task_owner_kinds_match_the_aggregate()
    {
        var owners = OwnerNames<TaskAggregate>();

        // A scan that matches nothing must fail rather than pass vacuously: a rename of the columns would
        // otherwise turn this guard off silently.
        Assert.NotEmpty(owners);
        Assert.Equal(owners, MemberNames<TaskOwnerKind>());
    }

    /// <summary>
    /// The exclusion above is a hole in the scan, so it has to be held to naming something real. Two ways it
    /// could rot: the property gets renamed or removed, leaving a dead entry that excludes nothing while
    /// looking like it still guards something; or the concept flips and the reference becomes a genuine owner,
    /// at which point the exclusion would hide exactly the drift this file exists to catch.
    /// </summary>
    [Fact]
    public void The_provenance_exclusion_names_a_real_reference_that_is_not_an_owner()
    {
        var declared = typeof(TaskAggregate)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .ToHashSet();

        Assert.All(Provenance, name => Assert.Contains(name, declared));

        // And it is not quietly an owner after all: no enum member claims it.
        Assert.DoesNotContain("SourceNote", MemberNames<TaskOwnerKind>());
    }

    [Fact]
    public void Note_owner_kinds_match_the_aggregate()
    {
        var owners = OwnerNames<NoteAggregate>();

        Assert.NotEmpty(owners);
        Assert.Equal(owners, MemberNames<NoteOwnerKind>());
    }

    [Fact]
    public void Document_owner_kinds_match_the_aggregate()
    {
        var owners = OwnerNames<DocumentAggregate>();

        Assert.NotEmpty(owners);
        Assert.Equal(owners, MemberNames<DocumentOwnerKind>());
    }

    [Fact]
    public void The_note_and_document_sets_are_equal_today_and_still_separate_enums()
    {
        // Not a rule — a record. The two sets coincide, which is exactly why someone will propose merging them;
        // this states that the coincidence is known and the enums are separate on purpose. It fails only if the
        // sets stop matching, at which point the separation has already paid for itself.
        Assert.Equal(MemberNames<NoteOwnerKind>(), MemberNames<DocumentOwnerKind>());
        Assert.NotEqual(typeof(NoteOwnerKind), typeof(DocumentOwnerKind));
    }
}
