using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListCities;

/// <summary>The country scope is REQUIRED — the one deliberate divergence from the flat catalogues' optional
/// filters: cities scale with their parents and "every city of every country" is never a useful page. The
/// validator refuses an empty country id so the rule is a 400, not an accidental full scan.</summary>
public sealed record ListCitiesQuery(Guid CountryId, bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<CityDto>>>;
