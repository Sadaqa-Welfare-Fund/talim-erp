using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Queries.GetCurrency;

public sealed class GetCurrencyQueryHandler(ICurrencyRepository repository)
    : IRequestHandler<GetCurrencyQuery, Result<CurrencyDto>>
{
    private readonly ICurrencyRepository _repository = repository;

    public async ValueTask<Result<CurrencyDto>> Handle(GetCurrencyQuery request, CancellationToken cancellationToken)
    {
        var currency = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return currency is null
            ? Result<CurrencyDto>.NotFound()
            : Result<CurrencyDto>.Success(CurrencyMappers.ToDto(currency));
    }
}
