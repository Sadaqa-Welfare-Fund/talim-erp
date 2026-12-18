using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Documents;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;
using Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The three document endpoints hand the tags on: the list binds <c>tagIds</c> like its id filters, and both
/// writes copy the field into the command. An edit endpoint that dropped it would answer 200 and — being a full
/// replace — clear every tag the document carries.
/// </summary>
public class DocumentTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task List_binds_tagIds()
    {
        ListDocumentsQuery? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<DocumentDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<DocumentDto>>>, CancellationToken>(
                (q, _) => captured = (ListDocumentsQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<DocumentDto>>.Success(
                new PaginationResult<DocumentDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListDocumentsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString($"?tagIds={A}&tagIds={B}"), mediator.Object,
            Mock.Of<Talim.Erp.Identity.Abstractions.Authorization.ICurrentUserPermissions>());
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Upload_forwards_the_tags()
    {
        UploadDocumentCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<DocumentDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<DocumentDto>>, CancellationToken>((c, _) => captured = (UploadDocumentCommand)c)
            .Returns(ValueTask.FromResult(Result<DocumentDto>.Invalid(new ValidationError())));

        var bytes = new byte[] { 0x25, 0x50, 0x44, 0x46 };
        var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "mou.pdf");
        var ep = Factory.Create<UploadDocumentEndpoint>(mediator.Object, Mock.Of<ICurrentUserContext>());
        await ep.ExecuteAsync(
            new UploadDocumentRequest { File = file, Title = "Signed MoU", TagIds = [A, B] }, CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Update_forwards_the_tags()
    {
        UpdateDocumentMetadataCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<DocumentDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<DocumentDto>>, CancellationToken>(
                (c, _) => captured = (UpdateDocumentMetadataCommand)c)
            .Returns(ValueTask.FromResult(Result<DocumentDto>.Invalid(new ValidationError())));

        var ep = Factory.Create<UpdateDocumentMetadataEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object,
            Mock.Of<Talim.Erp.Identity.Abstractions.Authorization.ICurrentUserPermissions>());
        await ep.ExecuteAsync(
            new UpdateDocumentMetadataRequest("Signed MoU", Guid.NewGuid(), TagIds: [A, B]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }
}
