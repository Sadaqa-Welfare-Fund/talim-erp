using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;

/// <summary>Loads the project types whose ids are in the given set — so a project write can verify the
/// referenced project type id exists.</summary>
public sealed class ProjectTypesByIdsSpecification : Specification<ProjectType>
{
    public ProjectTypesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
