using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Api.Endpoints.Notes;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The note endpoints and the document permission. Attaching needs a document permission on top of
/// <c>notes.manage</c> (403 before the command runs); a create with no ids is unchanged and asks nothing.
/// </summary>
public class NoteDocumentsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ICurrentUserPermissions> _permissions = new();
    private CreateNoteCommand? _captured;

    public NoteDocumentsEndpointTests()
    {
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<NoteDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<NoteDto>>, CancellationToken>((c, _) => _captured = (CreateNoteCommand)c)
            .Returns(ValueTask.FromResult(Result<NoteDto>.Invalid(new ValidationError())));
    }

    private void Grant(params string[] keys) =>
        _permissions
            .Setup(p => p.HasPermissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) => keys.Contains(key));

    private CreateNoteEndpoint CreateEndpoint() =>
        Factory.Create<CreateNoteEndpoint>(_mediator.Object, Mock.Of<ICurrentUserContext>(), _permissions.Object);

    [Fact]
    public async Task Create_with_documents_without_document_permission_is_forbidden()
    {
        Grant();

        var result = await CreateEndpoint().ExecuteAsync(
            new CreateNoteRequest("Kickoff", DocumentIds: [A]), CancellationToken.None);

        Assert.IsType<ForbidHttpResult>(result.Result);
        _mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<NoteDto>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_with_documents_and_documents_read_forwards_them()
    {
        Grant(SrmPermissions.Documents.Read);

        await CreateEndpoint().ExecuteAsync(
            new CreateNoteRequest("Kickoff", DocumentIds: [A, B]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, _captured!.DocumentIds);
    }

    [Fact]
    public async Task Create_with_documents_and_documents_manage_forwards_them()
    {
        Grant(SrmPermissions.Documents.Manage);

        await CreateEndpoint().ExecuteAsync(
            new CreateNoteRequest("Kickoff", DocumentIds: [A]), CancellationToken.None);

        Assert.Equal(new[] { A }, _captured!.DocumentIds);
    }

    [Fact]
    public async Task Create_without_documents_does_not_ask_permissions()
    {
        await CreateEndpoint().ExecuteAsync(new CreateNoteRequest("Kickoff"), CancellationToken.None);

        Assert.NotNull(_captured);
        _permissions.Verify(
            p => p.HasPermissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(SrmPermissions.Documents.Read, true)]
    [InlineData(SrmPermissions.Documents.Manage, true)]
    [InlineData("srm:notes.read", false)]
    public async Task List_includes_documents_only_with_document_permission(string granted, bool expected)
    {
        Grant(granted);
        ListNotesQuery? captured = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<NoteDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<NoteDto>>>, CancellationToken>((q, _) => captured = (ListNotesQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<NoteDto>>.Success(new PaginationResult<NoteDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListNotesEndpoint>(_mediator.Object, _permissions.Object);
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(expected, captured!.IncludeDocuments);
    }
}
