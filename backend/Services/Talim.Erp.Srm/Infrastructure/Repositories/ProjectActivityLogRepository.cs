using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

public sealed class ProjectActivityLogRepository : EfRepository<SrmDbContext, ProjectActivityLog>,
    IProjectActivityLogRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the distinct-action projection, and capturing a primary-constructor
    /// parameter that is also passed to the base is CS9107 — an error under warnings-as-errors. The same
    /// shape <c>PartnerRepository</c> already carries, for the same reason.</summary>
    public ProjectActivityLogRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public async Task<IReadOnlyList<ProjectActivityLog>> ListRecentAsync(
        ActivityFeedFilter filter, int take, CancellationToken cancellationToken) =>
        await ListAsync(new ProjectActivityFeedSpecification(filter, take), cancellationToken);

    public Task<int> CountRecentAsync(ActivityFeedFilter filter, CancellationToken cancellationToken) =>
        CountAsync(new ProjectActivityFeedSpecification(filter), cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListDistinctActionsAsync(CancellationToken cancellationToken) =>
        await _dbContext.Set<ProjectActivityLog>()
            .Select(log => log.Action)
            .Distinct()
            .ToListAsync(cancellationToken);
}
