using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.CreateCurrencies;

/// <summary>Bulk-creates currencies with skip-existing de-duplication by code in a single transaction.</summary>
public sealed class CreateCurrenciesCommandHandler(ICurrencyRepository repository)
    : IRequestHandler<CreateCurrenciesCommand, Result>
{
    private readonly ICurrencyRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateCurrenciesCommand request, CancellationToken cancellationToken)
    {
        var distinct = request.Currencies
            .Where(c => !string.IsNullOrWhiteSpace(c.Code) && !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Code.Trim().ToUpperInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinct.Count == 0)
        {
            return Result.Success();
        }

        var existing = await _repository.ListAsync(
            new CurrenciesByCodesSpecification(distinct.Select(c => c.Code)), cancellationToken);
        var existingCodes = existing.Select(c => c.Code.ToUpperInvariant()).ToHashSet();

        var toInsert = distinct
            .Where(c => !existingCodes.Contains(c.Code.Trim().ToUpperInvariant()))
            .Select(c => Currency.Create(c.Code, c.Name))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
