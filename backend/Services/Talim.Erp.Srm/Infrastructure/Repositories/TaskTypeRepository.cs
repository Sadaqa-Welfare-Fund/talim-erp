using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke TaskType repository (AGENTS.md rule #4).</summary>
public sealed class TaskTypeRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, TaskType>(dbContext), ITaskTypeRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new TaskTypesByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<TaskType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new TaskTypesByIdsSpecification(distinct), cancellationToken);
    }
}
