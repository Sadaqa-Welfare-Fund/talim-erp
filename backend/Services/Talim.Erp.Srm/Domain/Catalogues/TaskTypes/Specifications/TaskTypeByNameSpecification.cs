using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

/// <summary>Finds a task type by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class TaskTypeByNameSpecification : Specification<TaskType>
{
    public TaskTypeByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(t => t.Name.ToLower() == normalized);
    }
}
