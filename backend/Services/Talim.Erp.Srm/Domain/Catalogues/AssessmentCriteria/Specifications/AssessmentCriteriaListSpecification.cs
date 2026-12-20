using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

/// <summary>
/// Ordered list of assessment criteria, optionally narrowed to one partner type and optionally to active
/// only. Read-only projection. Unfiltered it spans every partner type and includes retired rows — the
/// administrative caller groups the result by <c>PartnerTypeId</c> itself and needs the retired ones to be
/// able to restore them. Ordering by name alone is enough for that: the group order comes from the caller's
/// own partner-type list, not from this query.
/// </summary>
public sealed class AssessmentCriteriaListSpecification : Specification<AssessmentCriterion>
{
    public AssessmentCriteriaListSpecification(Guid? partnerTypeId, bool? activeOnly)
    {
        if (partnerTypeId is { } id && id != Guid.Empty)
        {
            Query.Where(c => c.PartnerTypeId == id);
        }

        if (activeOnly == true)
        {
            Query.Where(c => c.IsActive);
        }

        Query
            .OrderBy(c => c.Name)
            .AsNoTracking();
    }
}
