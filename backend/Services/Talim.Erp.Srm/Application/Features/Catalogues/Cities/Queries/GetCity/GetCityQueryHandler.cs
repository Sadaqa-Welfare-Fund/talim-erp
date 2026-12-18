using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.GetCity;

public sealed class GetCityQueryHandler(ICityRepository repository)
    : IRequestHandler<GetCityQuery, Result<CityDto>>
{
    private readonly ICityRepository _repository = repository;

    public async ValueTask<Result<CityDto>> Handle(GetCityQuery request, CancellationToken cancellationToken)
    {
        var city = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return city is null
            ? Result<CityDto>.NotFound()
            : Result<CityDto>.Success(CityMappers.ToDto(city));
    }
}
