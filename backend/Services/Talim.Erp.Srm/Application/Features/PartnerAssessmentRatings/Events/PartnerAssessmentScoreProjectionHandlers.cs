using Mediator;
using Microsoft.Extensions.Logging;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;

// Both rating writes move the partner's stored score, so both recompute it — through the same code, because
// two write paths reaching two answers is the failure this feature was designed against.
//
// Placement is what makes this correct rather than one write behind. TransactionBehavior flushes the handler's
// staged writes, THEN drains domain events, THEN flushes again, THEN commits. A recompute running here queries
// a database that already contains the rating that triggered it, and its own write is flushed before the
// commit. The same recompute called inline from the command handler would read the state as it was before the
// write, because repositories only stage — and every test exercising a single write would still pass.

/// <summary>Recomputes the partner's stored score after a rating is recorded.</summary>
public sealed class PartnerAssessmentRatingRecordedDomainEventHandler(
    IPartnerAssessmentScoreProjector projector)
    : INotificationHandler<PartnerAssessmentRatingRecordedDomainEvent>
{
    public ValueTask Handle(PartnerAssessmentRatingRecordedDomainEvent notification, CancellationToken ct) =>
        projector.RefreshAsync(notification.PartnerId, notification.OccurredOnUtc, ct);
}

/// <summary>Recomputes the partner's stored score after a rating is retracted. The one that fails silently if
/// forgotten: the column would be right after every recording and wrong after every correction.</summary>
public sealed class PartnerAssessmentRatingRetractedDomainEventHandler(
    IPartnerAssessmentScoreProjector projector)
    : INotificationHandler<PartnerAssessmentRatingRetractedDomainEvent>
{
    public ValueTask Handle(PartnerAssessmentRatingRetractedDomainEvent notification, CancellationToken ct) =>
        projector.RefreshAsync(notification.PartnerId, notification.OccurredOnUtc, ct);
}

/// <summary>Recomputes one partner's stored assessment score — and with it the derived risk level — from its
/// ratings. One implementation, called by both event handlers, so the two write paths cannot reach different
/// answers. <paramref name="occurredOnUtc"/> is the triggering event's instant: the projector reads no clock,
/// so the risk transition it may raise is stamped with the moment the rating happened.</summary>
public interface IPartnerAssessmentScoreProjector
{
    ValueTask RefreshAsync(Guid partnerId, DateTimeOffset occurredOnUtc, CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class PartnerAssessmentScoreProjector(
    IPartnerRepository partners,
    IPartnerAssessmentRatingRepository ratings,
    ILogger<PartnerAssessmentScoreProjector> logger) : IPartnerAssessmentScoreProjector
{
    public async ValueTask RefreshAsync(
        Guid partnerId, DateTimeOffset occurredOnUtc, CancellationToken cancellationToken)
    {
        var partner = await partners.GetByIdAsync(partnerId, cancellationToken);
        if (partner is null)
        {
            // Unreachable in practice: the command that raised the event loaded this partner to validate the
            // write. Logged and skipped rather than thrown because failing the commit over a partner that
            // cannot be missing would trade an impossible inconsistency for a real outage.
            logger.LogWarning(
                "Assessment score projection: partner {PartnerId} not found — skipping recompute.", partnerId);
            return;
        }

        var aggregates = await ratings.GetCriterionAveragesAsync(partnerId, cancellationToken);

        partner.SetAssessmentScore(PartnerAssessmentScoreCalculator.Calculate(aggregates), occurredOnUtc);
        await partners.UpdateAsync(partner, cancellationToken);
    }
}
