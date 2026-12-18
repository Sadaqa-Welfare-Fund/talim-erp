using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;

namespace Talim.Erp.Srm.Application.Features.Partners.Events;

// Each lifecycle transition appends one activity-log row. The write is staged on the module DbContext and
// commits atomically with the status change via TransactionBehavior; OccurredOnUtc is the event's timestamp, so
// the domain reads no clock.

public sealed class PartnerActivatedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerActivatedDomainEvent>
{
    public async ValueTask Handle(PartnerActivatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "Activated", "Partner activated.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerSuspendedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerSuspendedDomainEvent>
{
    public async ValueTask Handle(PartnerSuspendedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "Suspended", "Partner suspended.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerArchivedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerArchivedDomainEvent>
{
    public async ValueTask Handle(PartnerArchivedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "Archived", "Partner archived.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerRestoredDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerRestoredDomainEvent>
{
    public async ValueTask Handle(PartnerRestoredDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(notification.PartnerId, "Restored", "Partner restored to active.", notification.OccurredOnUtc),
            cancellationToken);
}
