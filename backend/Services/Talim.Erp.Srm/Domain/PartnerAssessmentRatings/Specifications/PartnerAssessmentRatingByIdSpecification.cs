using Ardalis.Specification;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Specifications;

/// <summary>
/// Loads one rating by its id. There is no <c>Include</c> — a rating has no children — so this exists for one
/// reason, and it is the whole reason it is worth having.
/// <para>
/// The inherited <c>GetByIdAsync</c> resolves to EF's <c>FindAsync</c>, a primary-key lookup that consults the
/// change tracker before it queries; how that composes with a global soft-delete filter is a property of the
/// persistence framework rather than a decision this module made. A specification is a plain LINQ query, so
/// the filter applies, always. <c>NoteByIdSpecification</c> made the same call for the same reason.
/// </para>
/// <para>
/// What that buys: retracting an already-retracted rating is a deterministic <c>404</c>, because a retracted
/// rating does not exist as far as any read is concerned.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingByIdSpecification
    : Specification<PartnerAssessmentRating>, ISingleResultSpecification<PartnerAssessmentRating>
{
    public PartnerAssessmentRatingByIdSpecification(Guid id) => Query.Where(r => r.Id == id);
}
