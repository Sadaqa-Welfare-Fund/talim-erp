using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Queries.GetCountry;

public sealed class GetCountryQueryHandler(ICountryRepository repository)
    : IRequestHandler<GetCountryQuery, Result<CountryDto>>
{
    private readonly ICountryRepository _repository = repository;

    public async ValueTask<Result<CountryDto>> Handle(GetCountryQuery request, CancellationToken cancellationToken)
    {
        var country = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return country is null
            ? Result<CountryDto>.NotFound()
            : Result<CountryDto>.Success(CountryMappers.ToDto(country));
    }
}
