using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;

namespace Talim.Erp.Srm.Application.Features.Partners.Events;

public sealed class PartnerCreatedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerCreatedDomainEvent>
{
    public async ValueTask Handle(PartnerCreatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId, "Created", $"Partner '{notification.Name}' created.", notification.OccurredOnUtc),
            cancellationToken);
}
