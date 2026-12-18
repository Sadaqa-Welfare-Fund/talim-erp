using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Documents;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Notes on the document read: one notes lookup for the whole page, the repository's newest-first order kept per
/// document, a note on two documents of the page listed under both, authors and tags folded into the lookups the
/// resolver already makes, and nothing looked up for a caller without the note permission.
/// </summary>
public class DocumentNotesReadTests
{
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly Mock<IUserDisplayNameDirectory> _users = new();
    private readonly Mock<IDocumentTypeRepository> _documentTypes = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ITagRepository> _tags = new();
    private readonly Mock<INoteRepository> _notes = new();
    private readonly DocumentType _type = DocumentType.Create("Photo");

    public DocumentNotesReadTests()
    {
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) => ids.ToDictionary(id => id, id => $"User {id:N}"[..9]));
        _documentTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([_type]);
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    private DocumentReferenceNameResolver Resolver() => new(
        _users.Object, _documentTypes.Object, _partners.Object, new Mock<ICampaignRepository>().Object,
        new Mock<IProjectRepository>().Object, new Mock<IContactRepository>().Object,
        new Mock<ITaskRepository>().Object, _tags.Object, _notes.Object);

    private void NotesOnDocuments(params Note[] notes) =>
        _notes.Setup(r => r.ListByDocumentIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(notes);

    private Document NewDocument() =>
        Document.Create(
            "Pump house", _type.Id, $"2026/12/{Guid.NewGuid():N}", "pump.jpg", "image/jpeg", 2048, Guid.NewGuid(),
            partnerId: PartnerId);

    private static Note NewNote(string body, Guid[] documentIds, Guid[]? tagIds = null) =>
        Note.Create(body, Guid.NewGuid(), partnerId: PartnerId, tagIds: tagIds, documentIds: documentIds);

    [Fact]
    public async Task Resolver_lists_notes_per_document_newest_first()
    {
        var a = NewDocument();
        var b = NewDocument();
        var newer = NewNote("Newer", [a.Id, b.Id]);
        var older = NewNote("Older", [a.Id]);
        NotesOnDocuments(newer, older);

        var names = await Resolver().ResolveForListAsync([a, b], includeNotes: true, CancellationToken.None);

        Assert.Equal(["Newer", "Older"], names.NotesFor(a.Id).Select(n => n.Body));
        Assert.Equal(["Newer"], names.NotesFor(b.Id).Select(n => n.Body));
    }

    [Fact]
    public async Task Resolver_names_note_authors_and_tags_retired_included()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([retired]);
        var a = NewDocument();
        var note = NewNote("Field visit", [a.Id], [retired.Id]);
        NotesOnDocuments(note);

        var names = await Resolver().ResolveForListAsync([a], includeNotes: true, CancellationToken.None);

        var item = Assert.Single(names.NotesFor(a.Id));
        Assert.Equal((note.AuthorUserId, $"User {note.AuthorUserId:N}"[..9]), (item.Author.Id, item.Author.Name));
        Assert.Equal([(retired.Id.ToString(), "Legacy")], item.Tags.Select(t => (t.Id, t.Name)));
        _users.Verify(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Resolver_drops_a_retracted_note()
    {
        var a = NewDocument();
        NotesOnDocuments();

        var names = await Resolver().ResolveForListAsync([a], includeNotes: true, CancellationToken.None);

        Assert.Empty(names.NotesFor(a.Id));
    }

    [Fact]
    public async Task Resolver_without_include_looks_nothing_up()
    {
        var a = NewDocument();

        var names = await Resolver().ResolveAsync(a, includeNotes: false, CancellationToken.None);

        Assert.Empty(names.NotesFor(a.Id));
        _notes.Verify(
            r => r.ListByDocumentIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ToResponse_carries_notes()
    {
        var a = NewDocument();
        var note = new DocumentNoteDto(
            Guid.NewGuid(), "Field visit", new UserRefDto(Guid.NewGuid(), "Amina"), DateTimeOffset.UnixEpoch,
            [new CatalogueRefDto("t1", "Water")]);
        var names = DocumentReferenceNames.From().WithNotes([(a.Id, note)]);

        var response = DocumentMappers.ToResponse(DocumentMappers.ToDto(a, names));

        var item = Assert.Single(response.Notes);
        Assert.Equal((note.Id, "Field visit", "Amina", "Water"),
            (item.Id, item.Body, item.Author.Name, item.Tags.Single().Name));
    }

    // ── Endpoints ────────────────────────────────────────────────────────────

    private static Mock<ICurrentUserPermissions> Granting(params string[] keys)
    {
        var permissions = new Mock<ICurrentUserPermissions>();
        permissions.Setup(p => p.HasPermissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) => keys.Contains(key));
        return permissions;
    }

    [Theory]
    [InlineData(SrmPermissions.Notes.Read, true)]
    [InlineData(SrmPermissions.Notes.Manage, false)]
    [InlineData(SrmPermissions.Documents.Read, false)]
    public async Task List_includes_notes_only_with_note_permission(string granted, bool expected)
    {
        ListDocumentsQuery? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<DocumentDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<DocumentDto>>>, CancellationToken>((q, _) => captured = (ListDocumentsQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<DocumentDto>>.Success(new PaginationResult<DocumentDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListDocumentsEndpoint>(mediator.Object, Granting(granted).Object);
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(expected, captured!.IncludeNotes);
    }

    [Theory]
    [InlineData(SrmPermissions.Notes.Read, true)]
    [InlineData(SrmPermissions.Documents.Manage, false)]
    public async Task UpdateMetadata_includes_notes_only_with_note_permission(string granted, bool expected)
    {
        UpdateDocumentMetadataCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<DocumentDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<DocumentDto>>, CancellationToken>((c, _) => captured = (UpdateDocumentMetadataCommand)c)
            .Returns(ValueTask.FromResult(Result<DocumentDto>.Invalid(new ValidationError())));

        var ep = Factory.Create<UpdateDocumentMetadataEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object, Granting(granted).Object);
        await ep.ExecuteAsync(new UpdateDocumentMetadataRequest("Signed MoU", Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(expected, captured!.IncludeNotes);
    }
}
