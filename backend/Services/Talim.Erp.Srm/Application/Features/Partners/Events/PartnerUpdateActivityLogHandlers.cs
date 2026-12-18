using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;

namespace Talim.Erp.Srm.Application.Features.Partners.Events;

// An edit appends one row like any transition does, committed atomically with the write. Two handlers rather
// than one because a partner has two edit commands: the profile and the compliance data are separate acts
// through separate endpoints, and a trail that could not tell them apart could not answer "who last touched
// this partner's compliance".
//
// The description names the fields that moved and carries no values — see UpdateActivityDescription.

public sealed class PartnerProfileUpdatedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerProfileUpdatedDomainEvent>
{
    public async ValueTask Handle(
        PartnerProfileUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId,
                "ProfileUpdated",
                UpdateActivityDescription.Compose("Partner profile updated", notification.ChangedFields),
                notification.OccurredOnUtc),
            cancellationToken);
}

public sealed class PartnerComplianceUpdatedDomainEventHandler(IPartnerActivityLogRepository log)
    : INotificationHandler<PartnerComplianceUpdatedDomainEvent>
{
    public async ValueTask Handle(
        PartnerComplianceUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            PartnerActivityLog.Create(
                notification.PartnerId,
                "ComplianceUpdated",
                UpdateActivityDescription.Compose("Partner compliance updated", notification.ChangedFields),
                notification.OccurredOnUtc),
            cancellationToken);
}
