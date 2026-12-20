namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// A partner's assessment score: one overall number and the breakdown it was derived from.
/// <para>
/// <see cref="OverallScore"/> is the mean of the per-criterion means listed in <see cref="Criteria"/> — each
/// criterion counting once, however many ratings stand behind it — and is derived from those same values, so
/// the total and the breakdown cannot disagree. It is <c>null</c>, never <c>0</c>, when no criterion has been
/// rated: zero is a score somebody gave, absent is nobody having given one.
/// </para>
/// <para>
/// The criteria are the union of what has been rated and what can be rated now, so one call drives both the
/// score panel and the form a user rates from.
/// </para>
/// </summary>
public sealed record PartnerAssessmentScoreResponse(
    Guid PartnerId,
    decimal? OverallScore,
    int RatedCriterionCount,
    IReadOnlyList<PartnerAssessmentCriterionScoreResponse> Criteria);

/// <summary>
/// One criterion in a partner's breakdown.
/// <para>
/// The criterion is nested as `{ id, name }` rather than flattened alongside the entry's own fields, so a
/// client renders it with the same code wherever a criterion appears. The remaining members describe the
/// <em>entry</em>, not the criterion, which is what the nesting makes visible.
/// </para>
/// <para>
/// <see cref="RatingCount"/> travels beside <see cref="AverageScore"/> because they are different claims: 4.5
/// from a single rating and 4.5 from twenty describe very different confidence, and an average published alone
/// hides which one it is.
/// </para>
/// <para>
/// <see cref="IsRatable"/> is true exactly when recording a new rating against this criterion would be
/// accepted — it is active and belongs to the partner's current type. A retired criterion, or one belonging to
/// a partner type this partner has since left, still appears with its average because its ratings still count;
/// it simply cannot receive new ones.
/// </para>
/// </summary>
public sealed record PartnerAssessmentCriterionScoreResponse(
    CatalogueItemResponse Criterion,
    bool IsRatable,
    decimal? AverageScore,
    int RatingCount);
