using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.SetCampaignTags;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Campaigns;

public sealed class SetCampaignTagsEndpoint(IMediator mediator)
    : Endpoint<SetCampaignTagsRequest, Results<Ok<CampaignResponse>, ValidationProblem, ProblemHttpResult>>
{
    public override void Configure()
    {
        Put(CampaignApiRoutes.SetTags);
        Policies(PermissionPolicy.For(SrmPermissions.Campaigns.Manage));
        Tags("Campaigns");
        Summary(s => s.Summary = "Replaces a campaign's tag set, leaving every other field untouched.");
    }

    public override async Task<Results<Ok<CampaignResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        SetCampaignTagsRequest req, CancellationToken ct)
    {
        var result = await mediator.Send(new SetCampaignTagsCommand(Route<Guid>("id"), req.TagIds), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CampaignMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
