using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Notes;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The two note endpoints hand the tags on: the list binds <c>tagIds</c> like its id filters, and the create — a
/// note's one write — copies the wire field into the command. An endpoint that dropped it would answer 201 with a
/// note that can never be tagged afterwards, a note being append-only.
/// </summary>
public class NoteTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task List_binds_tagIds()
    {
        ListNotesQuery? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<NoteDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<NoteDto>>>, CancellationToken>(
                (q, _) => captured = (ListNotesQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<NoteDto>>.Success(
                new PaginationResult<NoteDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListNotesEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString($"?tagIds={A}&tagIds={B}"), mediator.Object,
            Mock.Of<Talim.Erp.Identity.Abstractions.Authorization.ICurrentUserPermissions>());
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Create_forwards_the_tags()
    {
        CreateNoteCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<NoteDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<NoteDto>>, CancellationToken>((c, _) => captured = (CreateNoteCommand)c)
            .Returns(ValueTask.FromResult(Result<NoteDto>.Invalid(new ValidationError())));

        var ep = Factory.Create<CreateNoteEndpoint>(
            mediator.Object, Mock.Of<ICurrentUserContext>(), Mock.Of<Talim.Erp.Identity.Abstractions.Authorization.ICurrentUserPermissions>());
        await ep.ExecuteAsync(new CreateNoteRequest("Kickoff", TagIds: [A, B]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }
}
