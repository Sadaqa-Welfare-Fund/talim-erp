using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;

/// <summary>Finds a project type by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class ProjectTypeByNameSpecification : Specification<ProjectType>
{
    public ProjectTypeByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(t => t.Name.ToLower() == normalized);
    }
}
