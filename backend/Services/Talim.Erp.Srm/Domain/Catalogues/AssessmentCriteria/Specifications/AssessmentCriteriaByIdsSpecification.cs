using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

/// <summary>Finds the criteria whose ids are in the given set — one lookup so a partner's score can name every
/// criterion in its breakdown. Filters on nothing else: a retired criterion, and one belonging to a partner
/// type the rated partner has since left, both have to come back with their names.</summary>
public sealed class AssessmentCriteriaByIdsSpecification : Specification<AssessmentCriterion>
{
    public AssessmentCriteriaByIdsSpecification(IEnumerable<Guid> ids)
    {
        var distinct = ids.Distinct().ToHashSet();
        Query.Where(c => distinct.Contains(c.Id)).AsNoTracking();
    }
}
