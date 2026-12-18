using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaignStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Campaigns;

public sealed class GetCampaignStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<CampaignStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CampaignApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Campaigns.Read));
        Tags("Campaigns");
        Summary(s => s.Summary =
            "Campaign counts: the total and the split by status, across every campaign. "
            + "Takes no parameters — filters and paging sent anyway are ignored, not rejected. The total counts "
            + "archived campaigns (unlike the list's default page), so every status sums to it and a narrower "
            + "total can be derived.");
    }

    public override async Task<Results<Ok<CampaignStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        // Nothing is read off the request. A client reusing the list's filter object will send parameters here;
        // they are ignored rather than rejected, because sending a field this contract has no use for is not an
        // error worth a 400.
        var result = await _mediator.Send(new GetCampaignStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CampaignMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
