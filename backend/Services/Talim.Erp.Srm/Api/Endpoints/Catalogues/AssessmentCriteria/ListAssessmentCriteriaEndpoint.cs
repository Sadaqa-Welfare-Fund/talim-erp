using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Queries.ListAssessmentCriteria;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.AssessmentCriteria;

public sealed class ListAssessmentCriteriaEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<AssessmentCriterionResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.AssessmentCriteria.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Lists assessment criteria ordered by name, optionally narrowed to one partner type and to active " +
            "only. Unfiltered it spans every partner type and includes retired criteria, so an administrative " +
            "caller can group them by partner type id and restore retired ones.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<AssessmentCriterionResponse>>, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var query = new ListAssessmentCriteriaQuery(
            Query<Guid?>("partnerTypeId", isRequired: false),
            Query<bool?>("activeOnly", isRequired: false));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<AssessmentCriterionResponse>>(
                result.Value.Select(AssessmentCriterionMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
