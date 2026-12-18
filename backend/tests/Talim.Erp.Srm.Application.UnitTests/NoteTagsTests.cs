using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Note tags through the shared tag core. A note is append-only, so the create is the one write: it checks
/// existence and rule A (a new note holds nothing, so a retired tag is refused). Every response names the tags —
/// the create's and each list row's, since the list returns the note whole — and the list narrows on them.
/// </summary>
public class NoteTagsTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly Mock<INoteRepository> _repository = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<ITaskTypeRepository> _taskTypes = new();
    private readonly Mock<INoteReferenceNameResolver> _names = new();
    private readonly Mock<IUserDisplayNameDirectory> _userNames = new();
    private readonly Mock<ITagRepository> _tags = new();

    public NoteTagsTests()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _names.Setup(r => r.ResolveAsync(It.IsAny<Note>(), It.IsAny<TaskItem?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoteReferenceNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Note n, CancellationToken _) => n);
        _userNames.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
        KnownTags();
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private CreateNoteCommandHandler CreateHandler() => new(
        _repository.Object, _taskTypes.Object, _users.Object, _partners.Object,
        _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object, _names.Object,
        new FakeTimeProvider(Now), _tags.Object, new Mock<IDocumentRepository>().Object);

    private NoteReferenceNameResolver Resolver() => new(
        _userNames.Object, _partners.Object, _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object,
        _tags.Object, new Mock<IDocumentRepository>().Object, new Mock<IDocumentTypeRepository>().Object);

    private static CreateNoteCommand Create(IReadOnlyList<Guid>? tagIds) =>
        new("The kickoff went well.", Guid.NewGuid(), PartnerId: PartnerId, TagIds: tagIds);

    private static Note NewNote(params Guid[] tagIds) =>
        Note.Create("The kickoff went well.", Guid.NewGuid(), partnerId: PartnerId, tagIds: tagIds);

    // ── Create ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WithKnownTags_CarriesThem()
    {
        var a = Tag.Create("Donor");
        KnownTags(a);

        var result = await CreateHandler().Handle(Create([a.Id, a.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([a.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public async Task Create_WithAnUnknownTag_ReturnsInvalidAndAddsNothing()
    {
        var result = await CreateHandler().Handle(Create([Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("TagIds", error.Identifier);
        Assert.Equal(TagAssignment.UnknownTagsMessage, error.ErrorMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Rule A: a new note holds no tags, so every retired one would be a new assignment.</summary>
    [Fact]
    public async Task Create_WithARetiredTag_ReturnsInvalidAndAddsNothing()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await CreateHandler().Handle(Create([retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithoutTags_LooksNothingUp()
    {
        var result = await CreateHandler().Handle(Create(null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Tags);
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Names ────────────────────────────────────────────────────────────────

    /// <summary>Retired included: a note still reads back the name of a tag it was written with.</summary>
    [Fact]
    public async Task Resolver_NamesThePagesTags_RetiredIncluded()
    {
        var active = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(active, retired);
        var first = NewNote(active.Id);
        var second = NewNote(retired.Id, active.Id);

        var names = await Resolver().ResolveForListAsync([first, second], includeDocuments: false, CancellationToken.None);

        Assert.Equal("Donor", names.NameFor(active.Id));
        Assert.Equal("Legacy", names.NameFor(retired.Id));
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Resolver_NamesTheWrittenNotesTags()
    {
        var active = Tag.Create("Donor");
        KnownTags(active);

        var names = await Resolver().ResolveAsync(NewNote(active.Id), null, CancellationToken.None);

        Assert.Equal("Donor", names.NameFor(active.Id));
    }

    [Fact]
    public async Task Resolver_WithNoTagsOnThePage_LooksNothingUp()
    {
        await Resolver().ResolveForListAsync([NewNote()], includeDocuments: false, CancellationToken.None);

        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Mapper_NamesEachTag()
    {
        var tag = Guid.NewGuid();
        var note = NewNote(tag);
        var names = NoteReferenceNames.From([], [], [(tag, "Donor")]);

        var dto = NoteMappers.ToDto(note, names);

        var item = Assert.Single(dto.Tags);
        Assert.Equal((tag.ToString(), "Donor"), (item.Id, item.Name));
        Assert.Equal([(tag.ToString(), "Donor")], NoteMappers.ToResponse(dto).Tags.Select(t => (t.Id, t.Name)));
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_HandsTheTagsToTheSpecification()
    {
        var tag = Guid.NewGuid();
        ISpecification<Note>? captured = null;
        _repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<Note>>(), It.IsAny<CancellationToken>()))
            .Callback<ISpecification<Note>, CancellationToken>((s, _) => captured = s)
            .ReturnsAsync([]);
        _names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<Note>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoteReferenceNames.Empty);

        await new ListNotesQueryHandler(_repository.Object, _names.Object)
            .Handle(new ListNotesQuery(TagIds: [tag]), CancellationToken.None);

        Assert.True(captured!.IsSatisfiedBy(NewNote(tag)));
        Assert.False(captured.IsSatisfiedBy(NewNote()));
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Every_request_naming_tags_rejects_more_than_the_cap()
    {
        var over = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord + 1).Select(_ => Guid.NewGuid()).ToList();

        Assert.Contains(new CreateNoteCommandValidator().Validate(Create(over)).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new ListNotesQueryValidator().Validate(new ListNotesQuery(TagIds: over)).Errors,
            e => e.PropertyName == "TagIds");
    }

    [Fact]
    public void The_cap_counts_distinct_tags()
    {
        var repeated = Enumerable.Repeat(Guid.NewGuid(), TagAssignment.MaxTagsPerRecord + 5).ToList();

        Assert.DoesNotContain(new CreateNoteCommandValidator().Validate(Create(repeated)).Errors,
            e => e.PropertyName == "TagIds");
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
