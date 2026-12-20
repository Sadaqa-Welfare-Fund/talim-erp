using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.UpdateCampaignType;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.CampaignTypes;

public sealed class UpdateCampaignTypeEndpoint(IMediator mediator)
    : Endpoint<UpdateCampaignTypeRequest, Results<Ok<CampaignTypeResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.CampaignTypes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a campaign type's editable fields in full.");
    }

    public override async Task<Results<Ok<CampaignTypeResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateCampaignTypeRequest req, CancellationToken ct)
    {
        var command = new UpdateCampaignTypeCommand(Route<Guid>("id"), req.Name, req.Code, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CampaignTypeMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
