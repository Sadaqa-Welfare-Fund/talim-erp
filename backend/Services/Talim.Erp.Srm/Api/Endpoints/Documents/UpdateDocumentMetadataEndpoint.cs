using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

public sealed class UpdateDocumentMetadataEndpoint(IMediator mediator, ICurrentUserPermissions permissions)
    : Endpoint<UpdateDocumentMetadataRequest, Results<Ok<DocumentResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Put(DocumentApiRoutes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Documents.Manage));
        Tags("Documents");
        Summary(s => s.Summary =
            "Replaces a document's title, description, type and tags. The file and the owner are fixed at upload.");
    }

    public override async Task<Results<Ok<DocumentResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateDocumentMetadataRequest req, CancellationToken ct)
    {
        var command = new UpdateDocumentMetadataCommand(
            Route<Guid>("id"), req.Title, req.DocumentTypeId, req.Description, req.TagIds,
            await _permissions.HasPermissionAsync(SrmPermissions.Notes.Read, ct));

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(DocumentMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
