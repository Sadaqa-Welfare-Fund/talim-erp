using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;

/// <summary>
/// A judgement was withdrawn. The partner's score has to move, and this is the only way it can learn to: the
/// retraction is a soft delete performed by <c>SoftDeleteInterceptor</c> rewriting a <c>Remove()</c> into an
/// update, so no domain code on the aggregate runs unless something asks it to.
/// <para>
/// Carries the criterion and the score it withdrew, matching
/// <see cref="PartnerAssessmentRatingRecordedDomainEvent"/> — the activity log describes which judgement left,
/// and the score projector ignores the extra values as it ignores them on the recorded event.
/// </para>
/// <para>
/// <see cref="CriterionName"/> is a snapshot supplied by the caller rather than read from the aggregate: the
/// rating holds the criterion's id, never its name, because a criterion is another aggregate this one does not
/// navigate into. It is nullable where the recorded event's is not, and the asymmetry is the honest one: a
/// recording validates its criterion in the same handler that raises the event, so the name is guaranteed
/// there, while a retraction resolves a criterion that — barring data no write path can produce — is present
/// but is not guaranteed by this aggregate. A caller that cannot resolve it says so rather than inventing one.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingRetractedDomainEvent : DomainEventBase
{
    public PartnerAssessmentRatingRetractedDomainEvent(
        Guid partnerId,
        Guid assessmentCriterionId,
        string? criterionName,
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

    /// <summary>The criterion's name as the retracting caller resolved it, or <c>null</c> if it could not be.
    /// See the type remarks.</summary>
    public string? CriterionName { get; }

    /// <summary>The score that was withdrawn.</summary>
    public int Score { get; }
}
