using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

public sealed class PartnerActivityLogRepository : EfRepository<SrmDbContext, PartnerActivityLog>,
    IPartnerActivityLogRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the distinct-action projection, and capturing a primary-constructor
    /// parameter that is also passed to the base is CS9107 — an error under warnings-as-errors. The same
    /// shape <c>PartnerRepository</c> already carries, for the same reason.</summary>
    public PartnerActivityLogRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public async Task<IReadOnlyList<PartnerActivityLog>> ListRecentAsync(
        ActivityFeedFilter filter, int take, CancellationToken cancellationToken) =>
        await ListAsync(new PartnerActivityFeedSpecification(filter, take), cancellationToken);

    public Task<int> CountRecentAsync(ActivityFeedFilter filter, CancellationToken cancellationToken) =>
        CountAsync(new PartnerActivityFeedSpecification(filter), cancellationToken);

    /// <summary>
    /// The distinct action codes, deduplicated by the database.
    /// <para>
    /// A direct EF projection rather than a specification, and it has to be: <c>Ardalis.Specification</c> 9.3.1
    /// offers no <c>Distinct()</c> on its builder, and its <c>PostProcessingAction</c> runs in memory after
    /// materialisation — so a specification would pull every row's action string out of the table to deduplicate
    /// a few dozen values. <c>PartnerAssessmentRatingRepository.GetCriterionAveragesAsync</c> bypasses the
    /// specification layer for the same class of reason, being the module's other set-based aggregate.
    /// </para>
    /// </summary>
    public async Task<IReadOnlyList<string>> ListDistinctActionsAsync(CancellationToken cancellationToken) =>
        await _dbContext.Set<PartnerActivityLog>()
            .Select(log => log.Action)
            .Distinct()
            .ToListAsync(cancellationToken);
}
