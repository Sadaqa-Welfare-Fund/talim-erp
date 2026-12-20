using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Queries.ListCountries;

public sealed class ListCountriesQueryHandler(ICountryRepository repository)
    : IRequestHandler<ListCountriesQuery, Result<IReadOnlyCollection<CountryDto>>>
{
    private readonly ICountryRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<CountryDto>>> Handle(
        ListCountriesQuery request, CancellationToken cancellationToken)
    {
        var countries = await _repository.ListAsync(
            new CountriesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<CountryDto> items = countries.Select(CountryMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<CountryDto>>.Success(items);
    }
}
