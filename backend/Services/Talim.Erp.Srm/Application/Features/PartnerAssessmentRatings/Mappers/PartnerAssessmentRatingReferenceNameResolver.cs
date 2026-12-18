using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;

/// <summary>
/// Resolves a rating's two references — the criterion it judges and the user who gave it — to their names, one
/// lookup per kind for the whole page. The rater goes through a cross-module seam rather than a repository,
/// this module having no table to read users from.
/// <para>
/// Neither lookup filters, and neither may. <c>ListByIdsAsync</c> ignores <c>IsActive</c> and partner type on
/// purpose, so a rating against a retired criterion — or against one belonging to a partner type the partner
/// has since left — still reads back with its name; <c>GetDisplayNamesAsync</c> ignores active state on the
/// same terms. A rating is a historical record and naming it is not the moment to re-litigate whether its
/// subjects are still current.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingReferenceNameResolver(
    IUserDisplayNameDirectory users,
    IAssessmentCriterionRepository criteria)
    : IPartnerAssessmentRatingReferenceNameResolver
{
    public Task<PartnerAssessmentRatingReferenceNames> ResolveAsync(
        PartnerAssessmentRating rating, CancellationToken ct) => Build([rating], ct);

    public Task<PartnerAssessmentRatingReferenceNames> ResolveForListAsync(
        IEnumerable<PartnerAssessmentRating> ratings, CancellationToken ct) => Build(ratings, ct);

    private async Task<PartnerAssessmentRatingReferenceNames> Build(
        IEnumerable<PartnerAssessmentRating> ratings, CancellationToken ct)
    {
        var list = ratings.ToList();
        if (list.Count == 0)
        {
            // An empty page queries nothing: two lookups over no ids would return nothing and cost two round
            // trips to learn it.
            return PartnerAssessmentRatingReferenceNames.Empty;
        }

        // Distinct is what makes this one lookup rather than one per row: a page of twenty ratings across three
        // criteria by two people asks for three ids and two ids, not twenty and twenty.
        var criterionIds = list.Select(r => r.AssessmentCriterionId).Distinct().ToList();
        var raterIds = list.Select(r => r.RatedByUserId).Distinct().ToList();

        var criterionRows = await criteria.ListByIdsAsync(criterionIds, ct);
        var raterNames = await users.GetDisplayNamesAsync(raterIds, ct);

        return PartnerAssessmentRatingReferenceNames.From(
            criterionRows.Select(c => (c.Id, c.Name)),
            raterNames.Select(pair => (pair.Key, pair.Value)));
    }
}
