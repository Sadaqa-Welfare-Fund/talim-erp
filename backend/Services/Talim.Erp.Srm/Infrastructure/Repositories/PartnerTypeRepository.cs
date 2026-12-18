using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke PartnerType repository (AGENTS.md rule #4).</summary>
public sealed class PartnerTypeRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, PartnerType>(dbContext), IPartnerTypeRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new PartnerTypesByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<PartnerType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new PartnerTypesByIdsSpecification(distinct), cancellationToken);
    }
}
