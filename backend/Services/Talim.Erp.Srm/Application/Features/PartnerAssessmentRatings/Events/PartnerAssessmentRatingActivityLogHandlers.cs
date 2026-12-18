using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;

// A rating is its own aggregate, so PartnerAssessmentRating raises these events — but the log a reader consults
// for "what was decided about this partner" is the partner's, and moving where a decision is stored does not
// move where it is recorded. PrimaryContactChanged already takes this shape for the same reason.
//
// These sit beside the score projection handlers rather than inside them: two handlers on one event is the
// ordinary Mediator shape and needs no coordination. Each stages its own write on the module DbContext and
// TransactionBehavior flushes both, so the row and the recomputed score commit with the rating itself. Neither
// handler reads what the other writes, so their order is irrelevant.

public sealed class PartnerAssessmentRatingRecordedActivityLogHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerAssessmentRatingRecordedDomainEvent>
{
    public async ValueTask Handle(
        PartnerAssessmentRatingRecordedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId,
                "AssessmentRatingRecorded",
                $"Rated '{notification.CriterionName}' "
                + $"{notification.Score}/{PartnerAssessmentRating.MaxRating}.",
                notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerAssessmentRatingRetractedActivityLogHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerAssessmentRatingRetractedDomainEvent>
{
    public async ValueTask Handle(
        PartnerAssessmentRatingRetractedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId,
                "AssessmentRatingRetracted",
                Describe(notification),
                notification.OccurredOnUtc),
            cancellationToken);

    /// <summary>
    /// Reads as a withdrawal of the score that was given, not as a new judgement — "was 4/5" rather than "4/5".
    /// A retraction whose criterion could not be resolved says less rather than saying something invented; the
    /// command handler has already logged why the name is missing.
    /// </summary>
    private static string Describe(PartnerAssessmentRatingRetractedDomainEvent notification)
    {
        var score = $"was {notification.Score}/{PartnerAssessmentRating.MaxRating}";

        return string.IsNullOrWhiteSpace(notification.CriterionName)
            ? $"Retracted rating ({score})."
            : $"Retracted rating of '{notification.CriterionName}' ({score}).";
    }
}
