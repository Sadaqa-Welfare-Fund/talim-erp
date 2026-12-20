using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The follow-up half of a notes read: one lookup for the whole page, keyed on the notes that caused the tasks,
/// and skipped entirely when no note in the page asked for one.
/// <para>
/// The other references this resolver builds are exercised through the list handler. What is here is the part
/// that is not an id → name pair — a follow-up carries a status as well as a title, and it is found by a column
/// on the other aggregate rather than by an id the note holds.
/// </para>
/// </summary>
public class NoteFollowUpResolverTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly Mock<IUserDisplayNameDirectory> _users = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITaskRepository> _tasks = new();

    public NoteFollowUpResolverTests()
    {
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tasks.Setup(r => r.ListBySourceNoteIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    private NoteReferenceNameResolver Resolver() => new(
        _users.Object, _partners.Object, _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object,
        new Mock<ITagRepository>().Object, new Mock<IDocumentRepository>().Object,
        new Mock<IDocumentTypeRepository>().Object);

    private static Note NoteRequiringFollowUp() =>
        Note.Create("Delivery van turned away.", Guid.NewGuid(), partnerId: PartnerId, followUpRequired: true);

    private static Note PlainNote() =>
        Note.Create("Routine check-in.", Guid.NewGuid(), partnerId: PartnerId);

    private static TaskItem FollowUpFor(Guid noteId) =>
        TaskItem.Create(
            "Chase the border refusal", Now.AddDays(7), Now, Guid.NewGuid(), Guid.NewGuid(),
            TaskItemPriority.High, partnerId: PartnerId, sourceNoteId: noteId);

    [Fact]
    public async Task Resolves_a_notes_follow_up_with_its_title_and_status()
    {
        var note = NoteRequiringFollowUp();
        var task = FollowUpFor(note.Id);
        _tasks.Setup(r => r.ListBySourceNoteIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([task]);

        var names = await Resolver().ResolveForListAsync([note], includeDocuments: false, CancellationToken.None);

        var followUp = names.FollowUpFor(note.Id);
        Assert.NotNull(followUp);
        Assert.Equal(task.Id, followUp.Id);
        Assert.Equal("Chase the border refusal", followUp.Title);
        // The status is what makes this worth carrying — an id and a title cannot say whether the follow-up is
        // still outstanding.
        Assert.Equal(TaskItemStatus.Pending.Id, followUp.Status.Id);
        Assert.Equal(TaskItemStatus.Pending.DisplayName, followUp.Status.Name);
    }

    /// <summary>
    /// The state the aggregate deliberately allows: the note recorded that a follow-up was required and no task
    /// names it. Reported as exactly that — the flag stays true and the reference is null — rather than being
    /// collapsed into "no follow-up was wanted".
    /// </summary>
    [Fact]
    public async Task A_required_follow_up_with_no_surviving_task_resolves_to_nothing()
    {
        var note = NoteRequiringFollowUp();

        var names = await Resolver().ResolveForListAsync([note], includeDocuments: false, CancellationToken.None);

        Assert.True(note.FollowUpRequired);
        Assert.Null(names.FollowUpFor(note.Id));
    }

    /// <summary>
    /// The skip, and the reason it is safe: a note that recorded no follow-up cannot have one, so there is
    /// nothing a query could find. This is the same rule the four unused owner kinds already follow — "four
    /// queries a typical page never issues".
    /// </summary>
    [Fact]
    public async Task A_page_with_no_follow_ups_issues_no_lookup()
    {
        await Resolver().ResolveForListAsync([PlainNote(), PlainNote()], includeDocuments: false, CancellationToken.None);

        _tasks.Verify(
            r => r.ListBySourceNoteIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>One lookup for the page, not one per note — and only the notes that asked are in it.</summary>
    [Fact]
    public async Task A_mixed_page_asks_once_for_only_the_notes_that_required_one()
    {
        var wanted = NoteRequiringFollowUp();
        var other = NoteRequiringFollowUp();
        var plain = PlainNote();

        List<Guid>? asked = null;
        _tasks.Setup(r => r.ListBySourceNoteIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Guid> ids, CancellationToken _) => asked = ids.ToList())
            .ReturnsAsync([FollowUpFor(wanted.Id)]);

        var names = await Resolver().ResolveForListAsync([wanted, plain, other], includeDocuments: false, CancellationToken.None);

        _tasks.Verify(
            r => r.ListBySourceNoteIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.NotNull(asked);
        Assert.Equal([wanted.Id, other.Id], asked);
        Assert.DoesNotContain(plain.Id, asked);

        Assert.NotNull(names.FollowUpFor(wanted.Id));
        // Asked for, nothing came back — the same representable state as above, arrived at within one page.
        Assert.Null(names.FollowUpFor(other.Id));
        Assert.Null(names.FollowUpFor(plain.Id));
    }
}
