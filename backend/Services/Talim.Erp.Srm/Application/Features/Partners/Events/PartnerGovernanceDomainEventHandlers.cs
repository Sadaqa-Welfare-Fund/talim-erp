using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;

namespace Talim.Erp.Srm.Application.Features.Partners.Events;

// The compliance transitions append an activity-log row each, the same way the lifecycle transitions do. The
// write commits atomically with the state change; OccurredOnUtc is the event's timestamp.

public sealed class PartnerApprovedForNewProjectsDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerApprovedForNewProjectsDomainEvent>
{
    public async ValueTask Handle(
        PartnerApprovedForNewProjectsDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "Approved", "Partner approved for new projects.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerApprovalRevokedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerApprovalRevokedDomainEvent>
{
    public async ValueTask Handle(
        PartnerApprovalRevokedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "ApprovalRevoked", "Partner approval for new projects revoked.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerMouSignedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerMouSignedDomainEvent>
{
    public async ValueTask Handle(PartnerMouSignedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "MouSigned", "Partner MoU signed.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerDueDiligenceChangedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerDueDiligenceChangedDomainEvent>
{
    public async ValueTask Handle(
        PartnerDueDiligenceChangedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId,
                "DueDiligenceChanged",
                $"Due-diligence status changed to {notification.Status}.",
                notification.OccurredOnUtc),
            cancellationToken);
}

/// <summary>
/// Records a risk transition in the partner's activity log. The rating row beside it says what was scored; only
/// this row says what the score moved the partner's risk to.
/// </summary>
public sealed class PartnerRiskLevelChangedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerRiskLevelChangedDomainEvent>
{
    public async ValueTask Handle(
        PartnerRiskLevelChangedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId,
                "RiskLevelChanged",
                $"Risk level moved from {notification.Previous.DisplayName} "
                + $"to {notification.Current.DisplayName} ({Describe(notification.Score)}).",
                notification.OccurredOnUtc),
            cancellationToken);

    /// <summary>Names the score, or says plainly that there is none. "score 0.00" would be a number nobody gave.</summary>
    private static string Describe(decimal? score) =>
        score is { } value ? $"score {value:0.00}" : "no score";
}
