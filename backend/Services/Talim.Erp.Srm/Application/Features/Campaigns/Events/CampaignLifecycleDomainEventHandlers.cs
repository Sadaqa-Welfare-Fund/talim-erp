using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Events;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Events;

// Each lifecycle transition appends one activity-log row. The write is staged on the module DbContext and commits
// atomically with the status change via TransactionBehavior; OccurredOnUtc is the event's timestamp, so the
// domain reads no clock.

public sealed class CampaignManagerAssignedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignManagerAssignedDomainEvent>
{
    // Neither manager appears in the description — a bare id in stored text is unrenderable and unrepairable,
    // the log being append-only. The new manager is readable from the campaign row, the actor from the audit
    // columns; the previous manager lives only on the event, by design.
    public async ValueTask Handle(CampaignManagerAssignedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "ManagerAssigned", "Manager assigned.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class CampaignPlannedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignPlannedDomainEvent>
{
    public async ValueTask Handle(CampaignPlannedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "Planned", "Campaign planned.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class CampaignActivatedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignActivatedDomainEvent>
{
    public async ValueTask Handle(CampaignActivatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "Activated", "Campaign activated.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class CampaignCompletedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignCompletedDomainEvent>
{
    public async ValueTask Handle(CampaignCompletedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "Completed", "Campaign completed.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class CampaignReopenedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignReopenedDomainEvent>
{
    public async ValueTask Handle(CampaignReopenedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "Reopened", "Campaign reopened.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class CampaignArchivedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignArchivedDomainEvent>
{
    public async ValueTask Handle(CampaignArchivedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "Archived", "Campaign archived.", notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class CampaignRestoredDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignRestoredDomainEvent>
{
    public async ValueTask Handle(CampaignRestoredDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(notification.CampaignId, "Restored", "Campaign restored to active.", notification.OccurredOnUtc),
            cancellationToken);
}
