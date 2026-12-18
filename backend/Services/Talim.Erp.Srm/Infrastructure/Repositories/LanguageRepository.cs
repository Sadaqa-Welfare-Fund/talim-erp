using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Language repository (AGENTS.md rule #4).</summary>
public sealed class LanguageRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, Language>(dbContext), ILanguageRepository
{
    public async Task<bool> AllExistAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        // Distinct here, not in the caller: the count comparison below is only sound on a deduplicated set.
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return true;
        }

        var found = await CountAsync(new LanguagesByIdsSpecification(distinct), cancellationToken);
        return found == distinct.Count;
    }

    public async Task<IReadOnlyList<Language>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new LanguagesByIdsSpecification(distinct), cancellationToken);
    }
}
