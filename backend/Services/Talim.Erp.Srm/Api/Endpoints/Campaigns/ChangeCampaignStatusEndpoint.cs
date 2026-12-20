using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.ChangeCampaignStatus;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Campaigns;

public sealed class ChangeCampaignStatusEndpoint(IMediator mediator)
    : Endpoint<ChangeCampaignStatusRequest, Results<Ok<CampaignResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CampaignApiRoutes.ChangeStatus);
        Policies(PermissionPolicy.For(SrmPermissions.Campaigns.Manage));
        Tags("Campaigns");
        Summary(s => s.Summary = "Changes a campaign's status through a guarded lifecycle transition.");
    }

    public override async Task<Results<Ok<CampaignResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        ChangeCampaignStatusRequest req, CancellationToken ct)
    {
        var command = new ChangeCampaignStatusCommand(Route<Guid>("id"), req.Status);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CampaignMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
