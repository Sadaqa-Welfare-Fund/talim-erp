using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

/// <summary>
/// Finds a criterion by name (case-insensitive) <em>within one partner type</em>, for the unique-name check
/// on update. It takes the partner type id deliberately, and there is no name-only counterpart: uniqueness
/// here is composite, so a name on its own does not identify a criterion, and a name-only lookup would report
/// a collision against a different type's criterion that is allowed to exist.
/// </summary>
public sealed class AssessmentCriterionByNameSpecification : Specification<AssessmentCriterion>
{
    public AssessmentCriterionByNameSpecification(Guid partnerTypeId, string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(c => c.PartnerTypeId == partnerTypeId && c.Name.ToLower() == normalized);
    }
}
