using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Domain.Partners.Specifications;

/// <summary>
/// Matches the partner with this id only when it may be put on a new project — the
/// <see cref="Partner.AssignableToNewProjects"/> rule, handed to the database as-is so the query and the
/// aggregate cannot disagree.
/// <para>
/// Criteria-only, like <see cref="PartnersByIdsSpecification"/>: the answer is a yes/no, so loading the catalogue
/// links would be work whose result is discarded.
/// </para>
/// </summary>
public sealed class PartnerAssignableToNewProjectsSpecification : Specification<Partner>
{
    public PartnerAssignableToNewProjectsSpecification(Guid id)
    {
        Query.Where(p => p.Id == id).Where(Partner.AssignableToNewProjects);
    }
}
