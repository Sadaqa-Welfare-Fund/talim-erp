using Ardalis.Specification;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Specifications;

/// <summary>
/// Paged + ordered spec for one partner's ratings, optionally narrowed to a single criterion. Also serves the
/// total count — Ardalis <c>CountAsync</c> evaluates criteria-only, so counting with this spec ignores the
/// paging and reflects the filter. That shared evaluation is why the filters live here rather than in the
/// repository: a filter the count cannot see would make <c>totalCount</c> describe a different query than the
/// page. <c>NotesListSpecification</c> states the same.
/// <para>
/// Ordered newest first, tie-broken on <c>Id</c>. The tie-break is not decoration: two ratings written in the
/// same transaction share a <c>CreatedOnUtc</c> to the tick, and paging over an unstable order repeats and
/// skips rows across pages.
/// </para>
/// <para>
/// Nothing here mentions <c>IsDeleted</c> and nothing calls <c>IgnoreQueryFilters</c>. The global soft-delete
/// filter is the entire hiding mechanism for a retracted rating; a spec that opted out of it would be the one
/// way a retracted rating could leak back into a read — or into an average.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingsListSpecification : Specification<PartnerAssessmentRating>
{
    public PartnerAssessmentRatingsListSpecification(
        Guid partnerId, Guid? assessmentCriterionId, int pageNumber, int pageSize)
    {
        Query.Where(r => r.PartnerId == partnerId);

        if (assessmentCriterionId is { } criterionId && criterionId != Guid.Empty)
        {
            Query.Where(r => r.AssessmentCriterionId == criterionId);
        }

        Query
            .OrderByDescending(r => r.CreatedOnUtc)
            .ThenByDescending(r => r.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking();
    }
}
