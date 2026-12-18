using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Campaigns;

public sealed class CreateCampaignEndpoint(IMediator mediator)
    : Endpoint<CreateCampaignRequest, Results<Created<CampaignResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CampaignApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Campaigns.Manage));
        Tags("Campaigns");
        Summary(s => s.Summary = "Creates a new campaign.");
    }

    public override async Task<Results<Created<CampaignResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateCampaignRequest req, CancellationToken ct)
    {
        var command = new CreateCampaignCommand(
            req.Name,
            req.CampaignTypeId,
            req.StartDate,
            req.EndDate,
            req.Description,
            req.ManagerUserId,
            req.Status,
            req.TagIds);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // Built from the base rather than by substituting into the Get template: the template's id segment
            // carries a route constraint, so a placeholder replace would match nothing and quietly emit a
            // Location header still holding the placeholder.
            ResultStatus.Ok => TypedResults.Created(
                $"{CampaignApiRoutes.Base}/{result.Value.Id}",
                CampaignMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
