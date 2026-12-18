using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke CampaignType repository (AGENTS.md rule #4).</summary>
public sealed class CampaignTypeRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, CampaignType>(dbContext), ICampaignTypeRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new CampaignTypesByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<CampaignType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new CampaignTypesByIdsSpecification(distinct), cancellationToken);
    }
}
