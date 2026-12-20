using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

public sealed class CampaignActivityLogRepository : EfRepository<SrmDbContext, CampaignActivityLog>,
    ICampaignActivityLogRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the distinct-action projection, and capturing a primary-constructor
    /// parameter that is also passed to the base is CS9107 — an error under warnings-as-errors. The same
    /// shape <c>PartnerRepository</c> already carries, for the same reason.</summary>
    public CampaignActivityLogRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public async Task<IReadOnlyList<CampaignActivityLog>> ListRecentAsync(
        ActivityFeedFilter filter, int take, CancellationToken cancellationToken) =>
        await ListAsync(new CampaignActivityFeedSpecification(filter, take), cancellationToken);

    public Task<int> CountRecentAsync(ActivityFeedFilter filter, CancellationToken cancellationToken) =>
        CountAsync(new CampaignActivityFeedSpecification(filter), cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListDistinctActionsAsync(CancellationToken cancellationToken) =>
        await _dbContext.Set<CampaignActivityLog>()
            .Select(log => log.Action)
            .Distinct()
            .ToListAsync(cancellationToken);
}
