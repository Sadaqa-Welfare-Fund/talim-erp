using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Attachments on the note read: one documents lookup and one document-types lookup for the whole page, in the
/// order each note was written with, a removed document silently dropped, and nothing looked up when the caller
/// may not see documents or no note on the page carries one.
/// </summary>
public class NoteAttachmentsReadTests
{
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly Mock<IUserDisplayNameDirectory> _users = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ITagRepository> _tags = new();
    private readonly Mock<IDocumentRepository> _documents = new();
    private readonly Mock<IDocumentTypeRepository> _documentTypes = new();

    public NoteAttachmentsReadTests()
    {
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        KnownTypes();
    }

    private NoteReferenceNameResolver Resolver() => new(
        _users.Object, _partners.Object, new Mock<ICampaignRepository>().Object, new Mock<IProjectRepository>().Object,
        new Mock<IContactRepository>().Object, new Mock<ITaskRepository>().Object, _tags.Object,
        _documents.Object, _documentTypes.Object);

    private void KnownDocuments(params Document[] known) =>
        _documents.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) => known.Where(d => ids.Contains(d.Id)).ToList());

    private void KnownTypes(params DocumentType[] known) =>
        _documentTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) => known.Where(t => ids.Contains(t.Id)).ToList());

    private static Document NewDocument(Guid typeId, string title = "Pump house") =>
        Document.Create(
            title, typeId, $"2026/12/{Guid.NewGuid():N}", "pump.jpg", "image/jpeg", 2048, Guid.NewGuid(),
            partnerId: PartnerId);

    private static Note NewNote(params Guid[] documentIds) =>
        Note.Create("Photo attached.", Guid.NewGuid(), partnerId: PartnerId, documentIds: documentIds);

    [Fact]
    public async Task Resolver_lists_attachments_in_position_order()
    {
        var type = DocumentType.Create("Photo");
        var a = NewDocument(type.Id, "A");
        var b = NewDocument(type.Id, "B");
        KnownDocuments(a, b);
        KnownTypes(type);
        var note = NewNote(b.Id, a.Id);

        var names = await Resolver().ResolveForListAsync([note], includeDocuments: true, CancellationToken.None);

        var attachments = names.AttachmentsFor(note.Id);
        Assert.Equal([b.Id, a.Id], attachments.Select(x => x.Id));
        Assert.All(attachments, x => Assert.Equal("Photo", x.DocumentType.Name));
        Assert.Equal(("B", "pump.jpg", "image/jpeg", 2048L),
            (attachments.First().Title, attachments.First().OriginalFileName, attachments.First().ContentType, attachments.First().SizeBytes));
    }

    [Fact]
    public async Task Resolver_drops_a_removed_document()
    {
        var type = DocumentType.Create("Photo");
        var a = NewDocument(type.Id);
        KnownDocuments(a);
        KnownTypes(type);
        var note = NewNote(a.Id, Guid.NewGuid());

        var names = await Resolver().ResolveForListAsync([note], includeDocuments: true, CancellationToken.None);

        Assert.Equal([a.Id], names.AttachmentsFor(note.Id).Select(x => x.Id));
    }

    [Fact]
    public async Task Resolver_without_include_looks_nothing_up()
    {
        var note = NewNote(Guid.NewGuid());

        var names = await Resolver().ResolveForListAsync([note], includeDocuments: false, CancellationToken.None);

        Assert.Empty(names.AttachmentsFor(note.Id));
        _documents.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Resolver_with_no_links_on_the_page_looks_nothing_up()
    {
        await Resolver().ResolveForListAsync([NewNote()], includeDocuments: true, CancellationToken.None);

        _documents.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        _documentTypes.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The single-note overload serves the create; a create that sent ids already passed the gate.</summary>
    [Fact]
    public async Task Resolver_for_one_note_always_resolves_documents()
    {
        var type = DocumentType.Create("Photo");
        var a = NewDocument(type.Id);
        KnownDocuments(a);
        KnownTypes(type);
        var note = NewNote(a.Id);

        var names = await Resolver().ResolveAsync(note, null, CancellationToken.None);

        Assert.Equal([a.Id], names.AttachmentsFor(note.Id).Select(x => x.Id));
    }

    /// <summary>Attachments live in their own map, so an id shared with a name entry cannot collide (Z-B9).</summary>
    [Fact]
    public async Task Resolver_survives_a_document_type_id_equal_to_a_tag_id()
    {
        var type = DocumentType.Create("Photo");
        var a = NewDocument(type.Id);
        KnownDocuments(a);
        KnownTypes(type);
        var tag = Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates.Tag.Create("Water");
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([tag]);
        var note = Note.Create("Photo.", Guid.NewGuid(), partnerId: PartnerId, tagIds: [tag.Id], documentIds: [a.Id]);
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string> { [note.AuthorUserId] = "Amina" });

        var names = await Resolver().ResolveForListAsync([note], includeDocuments: true, CancellationToken.None);

        Assert.Single(names.AttachmentsFor(note.Id));
        Assert.Equal("Water", names.NameFor(tag.Id));
    }

    [Fact]
    public async Task List_hands_include_documents_to_the_resolver()
    {
        var repository = new Mock<INoteRepository>();
        repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<Note>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var names = new Mock<INoteReferenceNameResolver>();
        names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<Note>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoteReferenceNames.Empty);

        await new ListNotesQueryHandler(repository.Object, names.Object)
            .Handle(new ListNotesQuery(IncludeDocuments: true), CancellationToken.None);

        names.Verify(n => n.ResolveForListAsync(It.IsAny<IEnumerable<Note>>(), true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void ToResponse_carries_documents()
    {
        var note = NewNote();
        var attachment = new NoteAttachmentDto(
            Guid.NewGuid(), "Pump house", "pump.jpg", "image/jpeg", 2048, new CatalogueRefDto("t1", "Photo"));
        var names = NoteReferenceNames.From([], [(note.Id, [attachment])]);

        var response = NoteMappers.ToResponse(NoteMappers.ToDto(note, names));

        var item = Assert.Single(response.Documents);
        Assert.Equal((attachment.Id, "Pump house", "pump.jpg", "image/jpeg", 2048L, "t1", "Photo"),
            (item.Id, item.Title, item.OriginalFileName, item.ContentType, item.SizeBytes, item.DocumentType.Id, item.DocumentType.Name));
    }
}
