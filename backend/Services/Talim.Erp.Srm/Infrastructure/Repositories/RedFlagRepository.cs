using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke RedFlag repository (AGENTS.md rule #4).</summary>
public sealed class RedFlagRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, RedFlag>(dbContext), IRedFlagRepository
{
    public async Task<bool> AllExistAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        // Distinct here, not in the caller: the count comparison below is only sound on a deduplicated set.
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return true;
        }

        var found = await CountAsync(new RedFlagsByIdsSpecification(distinct), cancellationToken);
        return found == distinct.Count;
    }

    public async Task<IReadOnlyList<RedFlag>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new RedFlagsByIdsSpecification(distinct), cancellationToken);
    }
}
