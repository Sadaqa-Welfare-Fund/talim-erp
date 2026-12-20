using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Queries.ListCountries;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Countries;

public sealed class ListCountriesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<CountryResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.Countries.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists countries, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<CountryResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var query = new ListCountriesQuery(Query<bool?>("activeOnly", isRequired: false));
        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<CountryResponse>>(
                result.Value.Select(CountryMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
