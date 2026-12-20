using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.UpdateCurrency;

/// <summary>Loads the currency, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a code collision with a different currency.</summary>
public sealed class UpdateCurrencyCommandHandler(ICurrencyRepository repository)
    : IRequestHandler<UpdateCurrencyCommand, Result<CurrencyDto>>
{
    private readonly ICurrencyRepository _repository = repository;

    public async ValueTask<Result<CurrencyDto>> Handle(UpdateCurrencyCommand request, CancellationToken cancellationToken)
    {
        var currency = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (currency is null)
        {
            return Result<CurrencyDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new CurrencyByCodeSpecification(request.Code), cancellationToken);
        if (existing is not null && existing.Id != currency.Id)
        {
            return Result<CurrencyDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Code),
                ErrorMessage = $"A currency with code '{request.Code.Trim().ToUpperInvariant()}' already exists.",
            });
        }

        currency.Update(request.Code, request.Name, request.IsActive);
        await _repository.UpdateAsync(currency, cancellationToken);

        return Result<CurrencyDto>.Success(CurrencyMappers.ToDto(currency));
    }
}
