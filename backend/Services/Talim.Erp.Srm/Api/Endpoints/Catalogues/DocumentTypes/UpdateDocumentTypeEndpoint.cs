using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.UpdateDocumentType;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.DocumentTypes;

public sealed class UpdateDocumentTypeEndpoint(IMediator mediator)
    : Endpoint<UpdateDocumentTypeRequest, Results<Ok<DocumentTypeResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.DocumentTypes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a document type's editable fields in full.");
    }

    public override async Task<Results<Ok<DocumentTypeResponse>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(UpdateDocumentTypeRequest req, CancellationToken ct)
    {
        var command = new UpdateDocumentTypeCommand(
            Route<Guid>("id"), req.Name, req.Description, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(DocumentTypeMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
