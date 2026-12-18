namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// One rating within a submission: the criterion judged, the score, and the evidence behind it.
/// <para>
/// The partner is not here — it is in the route. Neither is the author: it is resolved from the authenticated
/// request, and a field naming it would be ignored rather than honoured. A client that could name the author
/// could record a judgement in somebody else's name, and a rating is append-only, so nothing could correct it
/// afterwards; it would also leave that rating retractable only by the user it was attributed to.
/// </para>
/// <para>
/// <c>Comment</c> is required when <c>Score</c> is at or below the low-score threshold and optional above it.
/// </para>
/// </summary>
public sealed record CreatePartnerAssessmentRatingItem(
    Guid AssessmentCriterionId,
    int Score,
    string? Comment);

/// <summary>
/// Records one or more ratings against the rated partner's own type's criteria, as a single act of judgement.
/// <para>
/// <strong>All-or-nothing.</strong> Either every entry is recorded or none is. That is what the batch buys over
/// one request per criterion: a user who scores a partner on eight criteria and loses the fifth request would
/// otherwise be left with a partner rated on seven of them, with nothing recording that the eight were one
/// judgement. A refusal names the entry that caused it — <c>Ratings[2].Comment</c>, not <c>Comment</c> — so a
/// client rendering one field per criterion can put each message on the field responsible.
/// </para>
/// <para>
/// <strong>A criterion may appear only once per request.</strong> Rating the same criterion repeatedly
/// <em>over time</em> stays the feature it always was, and nothing about the stored data constrains it; two
/// entries for one criterion in a <em>single</em> submission is a client defect, since a form has one field per
/// criterion. Accepting it would record two contradictory judgements from one act, both counting toward that
/// criterion's average, with nothing to say which was meant. <c>CreateAssessmentCriteriaRequest</c> silently
/// <em>skips</em> its in-payload duplicates instead, and the difference is deliberate: that one seeds a
/// catalogue, where a repeated name is noise to drop, while this one records judgements, where a dropped entry
/// is a score the user believes they gave.
/// </para>
/// <para>
/// A wrapper rather than a bare top-level array. <c>CreateAssessmentCriteriaRequest</c> shows the array form
/// binds perfectly well, so this is not a binding constraint: it is that a top-level array leaves nowhere to
/// put a request-level field later without breaking every client, and this payload — unlike a list of names —
/// is the kind that grows one.
/// </para>
/// </summary>
public sealed record CreatePartnerAssessmentRatingRequest(
    IReadOnlyList<CreatePartnerAssessmentRatingItem> Ratings);
