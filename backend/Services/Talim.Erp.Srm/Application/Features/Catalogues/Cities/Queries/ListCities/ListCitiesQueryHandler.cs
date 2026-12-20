using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListCities;

public sealed class ListCitiesQueryHandler(ICityRepository repository)
    : IRequestHandler<ListCitiesQuery, Result<IReadOnlyCollection<CityDto>>>
{
    private readonly ICityRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<CityDto>>> Handle(
        ListCitiesQuery request, CancellationToken cancellationToken)
    {
        var cities = await _repository.ListAsync(
            new CitiesListSpecification(request.CountryId, request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<CityDto> items = cities.Select(CityMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<CityDto>>.Success(items);
    }
}
