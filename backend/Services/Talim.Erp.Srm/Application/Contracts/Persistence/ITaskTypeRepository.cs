using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface ITaskTypeRepository : IRepository<TaskType>, IReadRepository<TaskType>
{
    /// <summary>True when the supplied id exists in the TaskTypes catalogue. A task references exactly one
    /// type, so this is the single-id counterpart of the multi-valued catalogues' set checks.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The task-type rows for the supplied ids, in one lookup — a list resolves a whole page of tasks
    /// from one query. Does **not** filter by <c>IsActive</c>: a task referencing a retired type must still
    /// read back with that type's name.</summary>
    Task<IReadOnlyList<TaskType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
