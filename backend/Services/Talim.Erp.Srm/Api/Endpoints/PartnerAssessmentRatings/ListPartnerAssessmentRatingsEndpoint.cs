using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.ListPartnerAssessmentRatings;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.PartnerAssessmentRatings;

public sealed class ListPartnerAssessmentRatingsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<
        Results<Ok<PagedResponse<PartnerAssessmentRatingResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(PartnerAssessmentRatingApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Read));
        Tags("Partners");
        Summary(s => s.Summary =
            "Lists this partner's ratings (paged, newest first), optionally narrowed to one criterion. " +
            "Retracted ratings are absent. Each row carries its criterion id, so a caller groups by criterion.");
    }

    public override async Task<
        Results<Ok<PagedResponse<PartnerAssessmentRatingResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var query = new ListPartnerAssessmentRatingsQuery(
            Route<Guid>("partnerId"),
            Query<Guid?>("criterionId", isRequired: false),
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20);

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<PartnerAssessmentRatingResponse>(
                result.Value.Items.Select(PartnerAssessmentRatingMappers.ToResponse).ToList(),
                result.Value.PageNumber, result.Value.PageSize,
                result.Value.TotalCount, result.Value.TotalPages)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
