using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The note write with attachments: the validator caps the count, the handler refuses an unknown or removed
/// document before anything is constructed, accepts a document filed against any record, and hands the ids to the
/// note in the order they were sent.
/// </summary>
public class NoteDocumentsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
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
    private readonly Mock<ITagRepository> _tags = new();
    private readonly Mock<IDocumentRepository> _documents = new();

    private Note? _added;

    public NoteDocumentsTests()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _names.Setup(r => r.ResolveAsync(It.IsAny<Note>(), It.IsAny<TaskItem?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoteReferenceNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()))
            .Callback<Note, CancellationToken>((n, _) => _added = n)
            .ReturnsAsync((Note n, CancellationToken _) => n);
    }

    private void KnownDocuments(params Document[] known) =>
        _documents.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(d => ids.Contains(d.Id)).ToList());

    private CreateNoteCommandHandler CreateHandler() => new(
        _repository.Object, _taskTypes.Object, _users.Object, _partners.Object,
        _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object, _names.Object,
        new FakeTimeProvider(Now), _tags.Object, _documents.Object);

    private static CreateNoteCommand Create(IReadOnlyList<Guid>? documentIds) =>
        new("Pump house photo attached.", Guid.NewGuid(), PartnerId: PartnerId, DocumentIds: documentIds);

    private static Document NewDocument(Guid? partnerId = null) =>
        Document.Create(
            "Pump house", Guid.NewGuid(), $"2026/12/{Guid.NewGuid():N}", "pump.jpg", "image/jpeg", 2048,
            Guid.NewGuid(), partnerId: partnerId ?? PartnerId);

    // ── Validator ────────────────────────────────────────────────────────────

    [Fact]
    public void More_than_ten_document_ids_is_invalid()
    {
        var ids = Enumerable.Range(0, Note.MaxDocuments + 1).Select(_ => Guid.NewGuid()).ToList();

        var result = new CreateNoteCommandValidator().Validate(Create(ids));

        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith(nameof(CreateNoteCommand.DocumentIds)));
    }

    [Fact]
    public void Ten_document_ids_is_valid()
    {
        var ids = Enumerable.Range(0, Note.MaxDocuments).Select(_ => Guid.NewGuid()).ToList();

        var result = new CreateNoteCommandValidator().Validate(Create(ids));

        Assert.True(result.IsValid);
    }

    // ── Handler ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_with_an_unknown_document_returns_invalid_and_adds_nothing()
    {
        var known = NewDocument();
        KnownDocuments(known);

        var result = await CreateHandler().Handle(Create([known.Id, Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("DocumentIds", error.Identifier);
        Assert.Equal("One or more document ids do not exist.", error.ErrorMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_accepts_documents_filed_against_other_records()
    {
        var elsewhere = NewDocument(partnerId: Guid.NewGuid());
        KnownDocuments(elsewhere);

        var result = await CreateHandler().Handle(Create([elsewhere.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_hands_documents_to_the_note_in_order()
    {
        var a = NewDocument();
        var b = NewDocument();
        KnownDocuments(a, b);

        await CreateHandler().Handle(Create([b.Id, a.Id, b.Id]), CancellationToken.None);

        Assert.Equal([b.Id, a.Id], _added!.DocumentIds);
    }

    [Fact]
    public async Task Create_without_documents_looks_nothing_up()
    {
        var result = await CreateHandler().Handle(Create(null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _documents.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
