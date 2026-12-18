using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Events;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Events;

/// <summary>
/// An edit appends one row, committed atomically with the write. The description names the fields that moved
/// and carries no values.
/// </summary>
public sealed class CampaignUpdatedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignUpdatedDomainEvent>
{
    public async ValueTask Handle(CampaignUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(
                notification.CampaignId,
                "Updated",
                UpdateActivityDescription.Compose("Campaign updated", notification.ChangedFields),
                notification.OccurredOnUtc),
            cancellationToken);
}
