using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Country repository (AGENTS.md rule #4: handlers depend on this interface, never a raw
/// <c>IRepository&lt;T&gt;</c>).</summary>
public sealed class CountryRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, Country>(dbContext), ICountryRepository
{
    public async Task<bool> AllExistAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        // Distinct here, not in the caller: the count comparison below is only sound on a deduplicated set.
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return true;
        }

        var found = await CountAsync(new CountriesByIdsSpecification(distinct), cancellationToken);
        return found == distinct.Count;
    }

    public async Task<IReadOnlyList<Country>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new CountriesByIdsSpecification(distinct), cancellationToken);
    }
}
