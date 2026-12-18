using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.GetPartnerAssessmentScore;

/// <summary>
/// Folds one partner's ratings into a score. Everything the response decides is decided here — the union, the
/// ratable flag, the rounding, the ordering — because the repository returns raw numbers and nothing else.
/// <para>
/// <strong>The overall score is derived from the per-criterion averages this same response carries</strong>,
/// not from a second aggregate. That is what makes the total and the breakdown incapable of disagreeing, and
/// it is the whole mitigation for the defect this feature is designed against: a score computed one way in one
/// place and another way somewhere else, drifting apart silently.
/// </para>
/// </summary>
public sealed class GetPartnerAssessmentScoreQueryHandler(
    IPartnerAssessmentRatingRepository ratings,
    IPartnerRepository partners,
    IAssessmentCriterionRepository criteria)
    : IRequestHandler<GetPartnerAssessmentScoreQuery, Result<PartnerAssessmentScoreDto>>
{
    public async ValueTask<Result<PartnerAssessmentScoreDto>> Handle(
        GetPartnerAssessmentScoreQuery request, CancellationToken ct)
    {
        // The key lookup reads the root row and no navigation, which is what this needs — one column, the
        // partner's type — and all it needs.
        var partner = await partners.GetByIdAsync(request.PartnerId, ct);
        if (partner is null)
        {
            return Result<PartnerAssessmentScoreDto>.NotFound();
        }

        var aggregates = await ratings.GetCriterionAveragesAsync(request.PartnerId, ct);
        var byCriterion = aggregates.ToDictionary(a => a.AssessmentCriterionId);

        // What can be rated now.
        var active = await criteria.ListAsync(
            new AssessmentCriteriaListSpecification(partner.PartnerTypeId, activeOnly: true), ct);

        // The union: the active criteria of the partner's current type, plus every criterion carrying ratings.
        // The second half is why the names are resolved by id rather than taken off the by-type list — a
        // criterion reached only through the aggregates is retired, or belongs to a type this partner has since
        // left, and the by-type list can reach neither.
        var ids = active.Select(c => c.Id).Concat(byCriterion.Keys).Distinct().ToList();
        var resolved = await criteria.ListByIdsAsync(ids, ct);

        var items = new List<PartnerAssessmentCriterionScoreDto>(resolved.Count);
        foreach (var criterion in resolved)
        {
            byCriterion.TryGetValue(criterion.Id, out var aggregate);

            items.Add(new PartnerAssessmentCriterionScoreDto(
                // Nested rather than flattened: the criterion is a reference, the rest of the entry describes
                // the entry. No lookup is added here — every criterion in the union is already loaded.
                new CatalogueRefDto(criterion.Id.ToString(), criterion.Name),
                IsRatable(criterion, partner.PartnerTypeId),
                aggregate is null ? null : PartnerAssessmentScoreCalculator.RoundScore(aggregate.AverageScore),
                aggregate?.RatingCount ?? 0));
        }

        items.Sort((left, right) =>
            string.Compare(left.Criterion.Name, right.Criterion.Name, StringComparison.OrdinalIgnoreCase));

        // The overall figure comes from the shared calculator, not from a fold written here: the stored column
        // on Partner is produced by that same call, so the endpoint and the column cannot answer differently.
        // The aggregates it folds are the ones behind the averages listed above, so the total stays
        // reproducible by hand from the breakdown.
        var overall = PartnerAssessmentScoreCalculator.Calculate(aggregates);

        return Result<PartnerAssessmentScoreDto>.Success(new PartnerAssessmentScoreDto(
            partner.Id, overall, aggregates.Count, items));
    }

    /// <summary>Restates the two conditions <c>CreatePartnerAssessmentRatingCommandHandler</c> enforces before
    /// accepting a rating. Derived from the criterion itself rather than from which query it came out of, so
    /// the flag states the rule instead of an artefact of the lookup.</summary>
    private static bool IsRatable(AssessmentCriterion criterion, Guid partnerTypeId) =>
        criterion.IsActive && criterion.PartnerTypeId == partnerTypeId;
}
