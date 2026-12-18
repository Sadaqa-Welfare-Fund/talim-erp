using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Queries.ListCountries;

public sealed record ListCountriesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<CountryDto>>>;
