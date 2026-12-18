using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Queries.GetCountry;

public sealed record GetCountryQuery(Guid Id) : IRequest<Result<CountryDto>>;
