using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

/// <summary>Ordered list of task types, optionally filtered to active only. Read-only projection.</summary>
public sealed class TaskTypesListSpecification : Specification<TaskType>
{
    public TaskTypesListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(t => t.IsActive);
        }

        Query
            .OrderBy(t => t.Name)
            .AsNoTracking();
    }
}
