using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Document tags through the shared tag core. The upload checks existence and rule A against nothing held, and
/// does so before the bytes are stored — a refused tag must not leave a file behind. The metadata edit replaces
/// the set in full, against what the loaded document holds, so a retired tag it already carries survives. Every
/// response names the tags, and the list narrows on them.
/// </summary>
public class DocumentTagsTests
{
    private static readonly byte[] PdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];

    private readonly Mock<IDocumentRepository> _repository = new();
    private readonly Mock<IFileStorageService> _storage = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<IDocumentTypeRepository> _documentTypes = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<IDocumentReferenceNameResolver> _names = new();
    private readonly Mock<IUserDisplayNameDirectory> _userNames = new();
    private readonly Mock<ITagRepository> _tags = new();

    public DocumentTagsTests()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _documentTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _documentTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _storage.Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("2026/07/ffffffffffffffffffffffffffffffff");
        _names.Setup(r => r.ResolveAsync(It.IsAny<Document>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DocumentReferenceNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Document d, CancellationToken _) => d);
        _userNames.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
        KnownTags();
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private UploadDocumentCommandHandler UploadHandler() => new(
        _repository.Object, _storage.Object, _users.Object, _documentTypes.Object,
        _partners.Object, _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object,
        _names.Object, _tags.Object);

    private UpdateDocumentMetadataCommandHandler UpdateHandler() => new(
        _repository.Object, _documentTypes.Object, _names.Object, _tags.Object);

    private DocumentReferenceNameResolver Resolver() => new(
        _userNames.Object, _documentTypes.Object, _partners.Object, _campaigns.Object, _projects.Object,
        _contacts.Object, _tasks.Object, _tags.Object, new Mock<INoteRepository>().Object);

    private static UploadDocumentCommand Upload(IReadOnlyList<Guid>? tagIds) =>
        new(new MemoryStream(PdfBytes), "mou.pdf", PdfBytes.Length, "Signed MoU", Guid.NewGuid(), Guid.NewGuid(),
            PartnerId: Guid.NewGuid(), TagIds: tagIds);

    private static UpdateDocumentMetadataCommand Update(Guid id, IReadOnlyList<Guid>? tagIds) =>
        new(id, "Signed MoU", Guid.NewGuid(), TagIds: tagIds);

    private static Document NewDocument(params Guid[] tagIds) =>
        Document.Create(
            "Signed MoU", Guid.NewGuid(), "2026/07/ffffffffffffffffffffffffffffffff", "mou.pdf", "application/pdf",
            2048, Guid.NewGuid(), partnerId: Guid.NewGuid(), tagIds: tagIds);

    private void Stored(Document document) =>
        _repository.Setup(r => r.GetVisibleByIdAsync(document.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(document);

    // ── Upload ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Upload_WithKnownTags_CarriesThem()
    {
        var a = Tag.Create("Donor");
        KnownTags(a);

        var result = await UploadHandler().Handle(Upload([a.Id, a.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([a.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    /// <summary>Checked before the first irreversible step: a refused tag leaves no bytes behind.</summary>
    [Fact]
    public async Task Upload_WithAnUnknownTag_ReturnsInvalidAndStoresNothing()
    {
        var result = await UploadHandler().Handle(Upload([Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("TagIds", error.Identifier);
        Assert.Equal(TagAssignment.UnknownTagsMessage, error.ErrorMessage);
        _storage.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>Rule A: a new document holds no tags, so every retired one would be a new assignment.</summary>
    [Fact]
    public async Task Upload_WithARetiredTag_ReturnsInvalidAndStoresNothing()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await UploadHandler().Handle(Upload([retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        _storage.Verify(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Upload_WithoutTags_LooksNothingUp()
    {
        var result = await UploadHandler().Handle(Upload(null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Tags);
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Metadata edit ────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_ReplacesTheTags()
    {
        var old = Tag.Create("Old");
        var fresh = Tag.Create("Fresh");
        KnownTags(old, fresh);
        var document = NewDocument(old.Id);
        Stored(document);

        var result = await UpdateHandler().Handle(Update(document.Id, [fresh.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([fresh.Id], document.TagIds);
    }

    /// <summary>Full replace: an edit that names no tags clears them, as every other PUT in the module does.</summary>
    [Fact]
    public async Task Update_WithoutTags_ClearsThem()
    {
        var document = NewDocument(Guid.NewGuid());
        Stored(document);

        var result = await UpdateHandler().Handle(Update(document.Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(document.TagIds);
    }

    [Fact]
    public async Task Update_KeepsARetiredTagTheDocumentAlreadyHolds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var document = NewDocument(retired.Id);
        Stored(document);

        var result = await UpdateHandler().Handle(Update(document.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], document.TagIds);
    }

    [Fact]
    public async Task Update_RefusesANewlyAddedRetiredTagAndChangesNothing()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var document = NewDocument();
        Stored(document);

        var result = await UpdateHandler().Handle(Update(document.Id, [retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        Assert.Empty(document.TagIds);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Names ────────────────────────────────────────────────────────────────

    /// <summary>Retired included: a document still reads back the name of a tag it carries.</summary>
    [Fact]
    public async Task Resolver_NamesThePagesTags_RetiredIncluded()
    {
        var active = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(active, retired);

        var names = await Resolver().ResolveForListAsync(
            [NewDocument(active.Id), NewDocument(retired.Id, active.Id)], includeNotes: false, CancellationToken.None);

        Assert.Equal("Donor", names.NameFor(active.Id));
        Assert.Equal("Legacy", names.NameFor(retired.Id));
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Resolver_WithNoTagsOnThePage_LooksNothingUp()
    {
        await Resolver().ResolveForListAsync([NewDocument()], includeNotes: false, CancellationToken.None);

        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Mapper_NamesEachTag()
    {
        var tag = Guid.NewGuid();
        var names = DocumentReferenceNames.From([(tag, "Donor")]);

        var dto = DocumentMappers.ToDto(NewDocument(tag), names);

        var item = Assert.Single(dto.Tags);
        Assert.Equal((tag.ToString(), "Donor"), (item.Id, item.Name));
        Assert.Equal([(tag.ToString(), "Donor")], DocumentMappers.ToResponse(dto).Tags.Select(t => (t.Id, t.Name)));
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_HandsTheTagsToTheSpecification()
    {
        var tag = Guid.NewGuid();
        ISpecification<Document>? captured = null;
        _repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<Document>>(), It.IsAny<CancellationToken>()))
            .Callback<ISpecification<Document>, CancellationToken>((s, _) => captured = s)
            .ReturnsAsync([]);
        _names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<Document>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DocumentReferenceNames.Empty);

        await new ListDocumentsQueryHandler(_repository.Object, _names.Object)
            .Handle(new ListDocumentsQuery(TagIds: [tag]), CancellationToken.None);

        Assert.True(captured!.IsSatisfiedBy(NewDocument(tag)));
        Assert.False(captured.IsSatisfiedBy(NewDocument()));
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Every_request_naming_tags_rejects_more_than_the_cap()
    {
        var over = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord + 1).Select(_ => Guid.NewGuid()).ToList();

        Assert.Contains(new UploadDocumentCommandValidator().Validate(Upload(over)).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new UpdateDocumentMetadataCommandValidator().Validate(Update(Guid.NewGuid(), over)).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new ListDocumentsQueryValidator().Validate(new ListDocumentsQuery(TagIds: over)).Errors,
            e => e.PropertyName == "TagIds");
    }
}
