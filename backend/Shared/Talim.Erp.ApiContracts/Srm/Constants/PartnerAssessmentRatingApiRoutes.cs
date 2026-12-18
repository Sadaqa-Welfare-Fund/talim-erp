namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>
/// Routes for the judgements recorded about a partner.
/// <para>
/// Recording and listing are nested under the partner, because neither means anything without one and putting
/// it in the path makes a rating with no partner unrepresentable. Retraction is flat: a rating's id is globally
/// unique, so repeating the partner there would only create the chance for the path and the record to
/// disagree — the same split <c>CatalogueApiRoutes.AssessmentCriteria</c> makes, and the same reason
/// <c>NoteApiRoutes.Delete</c> is keyed by the note's own id.
/// </para>
/// <para>
/// There is no <c>Update</c>, and the absence is the rule rather than pending work: a rating is append-only, so
/// correcting one means retracting it and recording another.
/// </para>
/// <para>
/// The id segments are constrained to Guids so a literal sibling can never be routed as an id.
/// </para>
/// </summary>
public static class PartnerAssessmentRatingApiRoutes
{
    /// <summary>Nested under the partner: everything scoped to one partner's ratings hangs off here.</summary>
    public const string PartnerBase = $"{PartnerApiRoutes.Base}/{{partnerId:guid}}/assessment-ratings";

    public const string Create = PartnerBase;
    public const string List = PartnerBase;

    /// <summary>Flat, by the rating's own id. Retraction is a soft delete — the row survives, hidden from every
    /// read — so the DELETE verb is honest about the rating leaving, not about the row being destroyed.</summary>
    public const string Retract = "/api/assessment-ratings/{id:guid}";

    /// <summary>
    /// The partner's score: the overall number and the per-criterion breakdown behind it. A sibling of
    /// <see cref="List"/> rather than a variant — the list returns the individual judgements, this returns what
    /// they add up to, and the breakdown carries the criteria that can still be rated as well as those already
    /// rated, so one call serves both the score panel and the rating form.
    /// </summary>
    public const string Score = $"{PartnerApiRoutes.Base}/{{partnerId:guid}}/assessment-score";
}
