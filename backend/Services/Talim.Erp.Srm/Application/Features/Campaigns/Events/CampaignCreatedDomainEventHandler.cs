using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Events;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Events;

public sealed class CampaignCreatedDomainEventHandler(ICampaignActivityLogRepository log)
    : INotificationHandler<CampaignCreatedDomainEvent>
{
    public async ValueTask Handle(CampaignCreatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            CampaignActivityLog.Create(
                notification.CampaignId, "Created", $"Campaign '{notification.Name}' created.", notification.OccurredOnUtc),
            cancellationToken);
}
