using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

/// <summary>
/// Finds the criteria of one partner type whose (case-insensitive) names are in the given set — one lookup so
/// a bulk create can partition its payload into new vs already-existing. Scoped to the partner type because
/// a name already taken under a different type is not a collision.
/// </summary>
public sealed class AssessmentCriteriaByNamesSpecification : Specification<AssessmentCriterion>
{
    public AssessmentCriteriaByNamesSpecification(Guid partnerTypeId, IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(c => c.PartnerTypeId == partnerTypeId && normalized.Contains(c.Name.ToLower()));
    }
}
