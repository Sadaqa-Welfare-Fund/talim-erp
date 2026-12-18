using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.UpdatePartnerType;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.PartnerTypes;

public sealed class UpdatePartnerTypeEndpoint(IMediator mediator)
    : Endpoint<UpdatePartnerTypeRequest, Results<Ok<PartnerTypeResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.PartnerTypes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a partner type's editable fields in full.");
    }

    public override async Task<Results<Ok<PartnerTypeResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdatePartnerTypeRequest req, CancellationToken ct)
    {
        var command = new UpdatePartnerTypeCommand(Route<Guid>("id"), req.Name, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerTypeMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
