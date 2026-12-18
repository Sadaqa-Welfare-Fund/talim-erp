using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.GetPartnerAssessmentScore;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.PartnerAssessmentRatings;

public sealed class GetPartnerAssessmentScoreEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PartnerAssessmentScoreResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(PartnerAssessmentRatingApiRoutes.Score);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Read));
        Tags("Partners");
        Summary(s => s.Summary =
            "This partner's assessment score. The overall figure is the mean of the per-criterion means — each " +
            "criterion counts once, however many ratings stand behind it — not the mean of every rating. A " +
            "criterion nobody has rated is absent from the arithmetic rather than counted as zero, so adding or " +
            "retiring a criterion changes no partner's score. The breakdown lists what can still be rated as " +
            "well as what already has been, so it also drives the rating form.");
    }

    public override async Task<Results<Ok<PartnerAssessmentScoreResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(
            new GetPartnerAssessmentScoreQuery(Route<Guid>("partnerId")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerAssessmentRatingMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
