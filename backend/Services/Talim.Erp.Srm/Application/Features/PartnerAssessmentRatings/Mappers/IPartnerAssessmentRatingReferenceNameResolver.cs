using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;

/// <summary>
/// Resolves the names behind a rating's references, so a response can carry `{ id, name }` without the
/// aggregate ever knowing what a catalogue row or an Identity user is.
/// </summary>
public interface IPartnerAssessmentRatingReferenceNameResolver
{
    /// <summary>The criterion and the rater of one rating. The criterion is read through this module's own
    /// catalogue repository; the rater through a cross-module seam, this module having no table to read users
    /// from.</summary>
    Task<PartnerAssessmentRatingReferenceNames> ResolveAsync(
        PartnerAssessmentRating rating, CancellationToken cancellationToken);

    /// <summary>
    /// The same references, for a whole page. Each costs one lookup for the page, never one per row: the ids
    /// collapse to the handful of distinct values in use — a partner is typically rated across a few criteria
    /// by a few people, however many rows that produces.
    /// <para>
    /// An empty page issues no lookup at all.
    /// </para>
    /// </summary>
    Task<PartnerAssessmentRatingReferenceNames> ResolveForListAsync(
        IEnumerable<PartnerAssessmentRating> ratings, CancellationToken cancellationToken);
}
