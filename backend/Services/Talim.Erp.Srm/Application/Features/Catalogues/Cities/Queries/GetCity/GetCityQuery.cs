using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.GetCity;

/// <summary>By the city's own id — globally unique, so the country is not needed to resolve it.</summary>
public sealed record GetCityQuery(Guid Id) : IRequest<Result<CityDto>>;
