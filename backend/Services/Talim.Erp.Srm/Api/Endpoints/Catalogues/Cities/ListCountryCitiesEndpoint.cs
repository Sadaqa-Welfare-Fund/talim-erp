using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListCities;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Cities;

/// <summary>
/// The PICKER read — one country's active cities as `{ id, name }` items, under the form permission
/// (`srm.access`), not the catalogue-admin one: the dependent picker (select a country, choose among its
/// cities) is filled by ordinary form users. Cities deliberately do not join the aggregated catalogue
/// directory (its envelope has no parent dimension and its payload is every catalogue at once — the
/// `catalogue-directory` spec records the dependent-catalogue rule); this scoped route is how the directory's
/// principle — a form-needed catalogue must be reachable with the form permission — is honored for a
/// parented catalogue. Active only, like every directory-served select source.
/// </summary>
public sealed class ListCountryCitiesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<CatalogueItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.Cities.PickerList);
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "The active cities of the country in the route, as id+name items — the dependent city picker's " +
            "data source, readable by every SRM user.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<CatalogueItemResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ListCitiesQuery(Route<Guid>("countryId"), ActiveOnly: true), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<CatalogueItemResponse>>(
                result.Value.Select(c => new CatalogueItemResponse(c.Id.ToString(), c.Name)).ToList()),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
