using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Documents.Commands.DeleteDocument;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

public sealed class DeleteDocumentEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Delete(DocumentApiRoutes.Delete);
        Policies(PermissionPolicy.For(SrmPermissions.Documents.Manage));
        Tags("Documents");
        Summary(s => s.Summary =
            "Removes a document. The row is marked deleted and the stored file is deleted once that commits.");
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new DeleteDocumentCommand(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok or ResultStatus.NoContent => TypedResults.NoContent(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
