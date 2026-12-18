using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke ProjectType repository (AGENTS.md rule #4).</summary>
public sealed class ProjectTypeRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, ProjectType>(dbContext), IProjectTypeRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new ProjectTypesByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<ProjectType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new ProjectTypesByIdsSpecification(distinct), cancellationToken);
    }
}
