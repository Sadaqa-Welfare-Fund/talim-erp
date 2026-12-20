using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListCities;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Cities;

/// <summary>Administrative list of one country's cities. Unlike the flat catalogues the country scope is
/// required — cities scale with their parents, so an every-country page is refused rather than served.</summary>
public sealed class ListCitiesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<CityResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.Cities.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Lists one country's cities ordered by name (countryId is required), optionally active only. " +
            "Includes retired cities so an administrative caller can restore them.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<CityResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var query = new ListCitiesQuery(
            Query<Guid?>("countryId", isRequired: false) ?? Guid.Empty,
            Query<bool?>("activeOnly", isRequired: false));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<CityResponse>>(
                result.Value.Select(CityMappers.ToResponse).ToList()),
            // A missing/empty countryId is the validator's 400 — the required scope, not a server fault.
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
