using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Queries.ListCurrencies;

public sealed class ListCurrenciesQueryHandler(ICurrencyRepository repository)
    : IRequestHandler<ListCurrenciesQuery, Result<IReadOnlyCollection<CurrencyDto>>>
{
    private readonly ICurrencyRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<CurrencyDto>>> Handle(
        ListCurrenciesQuery request, CancellationToken cancellationToken)
    {
        var currencies = await _repository.ListAsync(
            new CurrenciesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<CurrencyDto> items = currencies.Select(CurrencyMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<CurrencyDto>>.Success(items);
    }
}
