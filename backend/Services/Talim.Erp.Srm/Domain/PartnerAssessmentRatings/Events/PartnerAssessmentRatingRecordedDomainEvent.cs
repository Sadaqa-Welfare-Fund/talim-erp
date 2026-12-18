using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;

/// <summary>
/// A judgement was recorded against a partner.
/// <para>
/// <strong>The payload names the act, not just its subject.</strong> This event once carried the partner id
/// alone, on the grounds that the rating's own values would be a second copy of data the handler was about to
/// read anyway. That reasoning held for exactly one consumer — the score projector, which recomputes from every
/// rating a partner has and therefore needs nothing from the event but the partner. It stops holding the moment
/// a second consumer exists that does <em>not</em> read the ratings: the activity log describes the single act
/// that happened, and re-reading the rating to describe it would cost two queries per entry of a batch to
/// recover values the raiser already held.
/// </para>
/// <para>
/// <see cref="CriterionName"/> is a snapshot taken when the rating was recorded, not a reference resolved at
/// read time. A criterion renamed or retired afterwards SHALL NOT rewrite what an existing log row says — an
/// audit trail records what was true when the act happened.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingRecordedDomainEvent : DomainEventBase
{
    public PartnerAssessmentRatingRecordedDomainEvent(
        Guid partnerId,
        Guid assessmentCriterionId,
        string criterionName,
        int score,
        DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        AssessmentCriterionId = assessmentCriterionId;
        CriterionName = criterionName;
        Score = score;
    }

    public Guid PartnerId { get; }

    public Guid AssessmentCriterionId { get; }

    /// <summary>The criterion's name as it stood when the rating was recorded. See the type remarks.</summary>
    public string CriterionName { get; }

    public int Score { get; }
}
