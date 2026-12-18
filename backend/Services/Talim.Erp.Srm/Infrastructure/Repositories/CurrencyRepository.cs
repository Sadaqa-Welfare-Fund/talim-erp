using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Currency repository (AGENTS.md rule #4).</summary>
public sealed class CurrencyRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, Currency>(dbContext), ICurrencyRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new CurrenciesByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<Currency>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new CurrenciesByIdsSpecification(distinct), cancellationToken);
    }
}
