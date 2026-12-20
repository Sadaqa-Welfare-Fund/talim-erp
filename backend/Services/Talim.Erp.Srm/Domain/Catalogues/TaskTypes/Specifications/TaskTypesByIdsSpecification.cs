using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

/// <summary>Loads the task types whose ids are in the given set — so a task write can verify the
/// referenced task type id exists.</summary>
public sealed class TaskTypesByIdsSpecification : Specification<TaskType>
{
    public TaskTypesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
