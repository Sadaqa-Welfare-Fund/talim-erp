using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Domain.Projects.Specifications;

/// <summary>
/// Matches the projects whose ids are in the given set — one lookup so a read referencing a project can name it
/// without a query per row.
/// <para>
/// Criteria-only: the tag links are not included — an { id, title } projection would
/// discard them anyway.
/// </para>
/// </summary>
public sealed class ProjectsByIdsSpecification : Specification<Project>
{
    public ProjectsByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(p => set.Contains(p.Id));
    }
}
