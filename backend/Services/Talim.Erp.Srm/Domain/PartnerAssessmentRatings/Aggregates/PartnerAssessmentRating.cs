using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;

namespace Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

/// <summary>
/// One judgement recorded about one partner against one of its type's assessment criteria: a score from
/// <see cref="MinRating"/> to <see cref="MaxRating"/>, the evidence behind it, and who gave it.
/// <para>
/// <strong>One row is one rating, not an assessment.</strong> There is no round, no period and no notion of a
/// partner being fully assessed — a user picks a criterion and scores it, as often as there is something to
/// say. Nothing here is unique on (partner, criterion): repeated ratings over time are the feature, and they
/// are what a per-criterion average is later computed from.
/// </para>
/// <para>
/// <strong>Append-only.</strong> There is no <c>Update</c>, and the absence is the rule rather than an
/// omission: an average taken over a mutable history is not reproducible — the same question asked twice could
/// answer differently with nothing recording why. Correcting a rating means retracting it and recording
/// another. <see cref="Notes.Aggregates.Note"/> states the same rule, as does <c>PurchaseOrderNote</c> in the
/// codebase this grew from.
/// </para>
/// <para>
/// The second <see cref="SoftDeletableEntity"/> in SRM. Retraction marks the row deleted rather than removing
/// it, so the global query filter takes it out of every read — which is what lets the score arithmetic that
/// reads these rows stay unaware that retraction exists at all, rather than having to remember to exclude a
/// flag.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRating : SoftDeletableEntity, IAggregateRoot
{
    /// <summary>Lower bound of the score, inclusive. Declared here and read by the validator rather than
    /// repeated as a literal: <c>stored-value-bounds</c> requires the single declaration, and the bound is the
    /// one rule this feature least affords to have two versions of.</summary>
    public const int MinRating = 1;

    /// <summary>Upper bound of the score, inclusive. See <see cref="MinRating"/>.</summary>
    public const int MaxRating = 5;

    /// <summary>At or below this score a comment is required. On a 1–5 scale 3 is the neutral middle, so 1 and
    /// 2 are the unambiguously negative values — and the family demands a reason exactly where an action is
    /// negative (<c>Project.PauseReason</c>, <c>RejectionReason</c>, <c>CancellationReason</c>) while leaving it
    /// optional on the happy path (<c>Partner.ApprovalReason</c>). A 2 with no evidence says something is wrong
    /// and nothing about what.</summary>
    public const int LowScoreCommentThreshold = 2;

    /// <summary>Bounds the <see cref="Comment"/> column; the create validator refuses a longer comment so it
    /// never reaches the database. The same width <c>Note.MaxBodyLength</c> uses, because it is the same kind
    /// of value — free prose a user types.</summary>
    public const int MaxCommentLength = 2000;

    private PartnerAssessmentRating()
    {
    }

    private PartnerAssessmentRating(
        Guid partnerId, Guid assessmentCriterionId, int score, string? comment, Guid ratedByUserId)
    {
        Id = Guid.NewGuid();
        PartnerId = partnerId;
        AssessmentCriterionId = assessmentCriterionId;
        Score = score;
        Comment = comment;
        RatedByUserId = ratedByUserId;
    }

    /// <summary>The partner being judged. Reference-by-id: this aggregate never navigates into Partner, and
    /// Partner holds no collection of these — a partner accumulates ratings without bound, and
    /// <c>partner-aggregate-loading</c> is the spec that exists because loading too much of a partner shipped
    /// undetected once already.</summary>
    public Guid PartnerId { get; private set; }

    /// <summary>What was judged. Checked before the write to be active and to belong to the rated partner's own
    /// partner type — a criterion of another type would produce a per-criterion average that looks valid and
    /// describes nothing. The criterion catalogue offers no delete, so this reference always resolves, however
    /// long the rating outlives the criterion's retirement.</summary>
    public Guid AssessmentCriterionId { get; private set; }

    public int Score { get; private set; }

    /// <summary>The evidence. Required at or below <see cref="LowScoreCommentThreshold"/>, optional above.
    /// Blank is stored as <c>null</c> rather than an empty string, so "no comment" has one representation.</summary>
    public string? Comment { get; private set; }

    /// <summary>
    /// Who gave the score. A bare local user id: it names a user in the Identity module, so it carries no
    /// foreign key and is checked through <c>IUserDirectory</c> before it is stored.
    /// <para>
    /// Deliberately <em>not</em> the audit <c>CreatedBy</c> column. That one is a <c>string?</c> the interceptor
    /// stamps — forensic data — and the retraction rule compares against this value, so leaving it in audit
    /// would rest a business rule on a column this class never writes. <see cref="Notes.Aggregates.Note"/>
    /// splits its author from <c>CreatedBy</c> for the same reasons.
    /// </para>
    /// </summary>
    public Guid RatedByUserId { get; private set; }

    /// <summary>
    /// Creates a rating from everything it will ever have. There is no second step and no setter.
    /// <para>
    /// The low-score comment rule is guarded here as well as validated, so the invariant holds for any caller —
    /// the validator's job is to turn the violation into a 400 naming the field instead of a 500, not to be the
    /// only thing enforcing it.
    /// </para>
    /// <para>
    /// Raises <see cref="Events.PartnerAssessmentRatingRecordedDomainEvent"/> so the partner's stored score is
    /// recomputed and the act is logged, both in the same transaction. <paramref name="nowUtc"/> is passed in
    /// rather than read here — the domain reads no clock.
    /// </para>
    /// <para>
    /// <paramref name="criterionName"/> is carried by the event and stored nowhere: this aggregate holds the
    /// criterion's id, and a name is the criterion's own data. It is a parameter rather than something the event
    /// resolves because the caller has already loaded the criterion to validate the write, so passing it costs
    /// nothing while re-reading it would cost a query per entry of a batch.
    /// </para>
    /// </summary>
    public static PartnerAssessmentRating Create(
        Guid partnerId, Guid assessmentCriterionId, string criterionName, int score, string? comment,
        Guid ratedByUserId, DateTimeOffset nowUtc)
    {
        Guard.Against.Default(partnerId);
        Guard.Against.Default(assessmentCriterionId);
        Guard.Against.NullOrWhiteSpace(criterionName);
        Guard.Against.Default(ratedByUserId);
        Guard.Against.OutOfRange(score, nameof(score), MinRating, MaxRating);

        var normalized = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

        if (normalized is not null)
        {
            Guard.Against.OutOfRange(normalized.Length, nameof(comment), 1, MaxCommentLength);
        }
        else if (score <= LowScoreCommentThreshold)
        {
            throw new ArgumentException(
                $"A score of {LowScoreCommentThreshold} or below requires a comment.", nameof(comment));
        }

        var rating = new PartnerAssessmentRating(partnerId, assessmentCriterionId, score, normalized, ratedByUserId);
        rating.RegisterDomainEvent(new PartnerAssessmentRatingRecordedDomainEvent(
            partnerId, assessmentCriterionId, criterionName.Trim(), score, nowUtc));
        return rating;
    }

    /// <summary>
    /// Announces that this rating is being withdrawn, so the partner's stored score is recomputed and the
    /// withdrawal is logged, both in the same transaction. Changes no state, and that is not an oversight.
    /// <para>
    /// The withdrawal itself is <c>repository.DeleteAsync</c>, which stages a <c>Remove()</c> that
    /// <c>SoftDeleteInterceptor</c> rewrites into an update. No domain code on this aggregate runs during that,
    /// so nothing would raise the event — and the stored score would be correct after every recording and
    /// wrong after every correction, silently. This method exists to close that hole, and the retract handler
    /// calls it beside the delete.
    /// </para>
    /// <para>
    /// It is the only public instance method here, and the aggregate stays append-only: it cannot change the
    /// score or the comment, and <c>PartnerAssessmentRatingTests</c> allow-lists it by name so anything that
    /// could still fails.
    /// </para>
    /// <para>
    /// <paramref name="criterionName"/> comes from the caller and is not guarded: this aggregate holds the
    /// criterion's id and never its name, so it has nothing to check the value against. A caller that could not
    /// resolve the name passes <c>null</c> — saying so is better than inventing a name that would then be stored
    /// in the activity log as if it were the criterion's own.
    /// </para>
    /// </summary>
    public void Retract(DateTimeOffset nowUtc, string? criterionName) =>
        RegisterDomainEvent(new PartnerAssessmentRatingRetractedDomainEvent(
            PartnerId, AssessmentCriterionId, criterionName, Score, nowUtc));
}
