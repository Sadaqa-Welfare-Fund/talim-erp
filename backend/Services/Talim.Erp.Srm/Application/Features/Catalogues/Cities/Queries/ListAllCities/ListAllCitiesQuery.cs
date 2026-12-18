using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListAllCities;

/// <summary>Every country's cities at once — the directory's query, and only the directory's. The country-scoped
/// <c>ListCitiesQuery</c> stays the admin surface (its validator refuses a missing country); this one exists so
/// the catalogue directory can serve the dependent picker's whole dataset in a single opt-in fetch, each city
/// carrying its <c>CountryId</c> for the client to group by.</summary>
public sealed record ListAllCitiesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<CityDto>>>;
