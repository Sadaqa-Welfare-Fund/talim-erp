using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartnerStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class GetPartnerStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PartnerStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(PartnerApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Read));
        Tags("Partners");
        Summary(s => s.Summary =
            "Partner counts across every partner: the total, the governance scalars (flagged, MoU signed, "
            + "approved for new projects), four partitions (status, risk level, due diligence, type) and two "
            + "tallies (red flags, operating countries). A byX partition sums to the total; a withX tally does "
            + "not — a partner appears once per value it carries and not at all if it carries none. Takes no "
            + "parameters; filters and paging sent anyway are ignored, not rejected.");
    }

    public override async Task<Results<Ok<PartnerStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetPartnerStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
