using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;

/// <summary>Ordered list of project types, optionally filtered to active only. Read-only projection.</summary>
public sealed class ProjectTypesListSpecification : Specification<ProjectType>
{
    public ProjectTypesListSpecification(bool? activeOnly)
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
