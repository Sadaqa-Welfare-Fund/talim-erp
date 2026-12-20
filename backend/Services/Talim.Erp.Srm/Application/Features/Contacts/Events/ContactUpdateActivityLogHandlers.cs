using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Events;

namespace Talim.Erp.Srm.Application.Features.Contacts.Events;

/// <summary>
/// An edit appends one row, committed atomically with the write. The description names the fields that moved
/// and carries no values — which for a contact is the difference between an audit line and a second copy of
/// everybody's e-mail address and phone number.
/// </summary>
public sealed class ContactUpdatedDomainEventHandler(IContactActivityLogRepository log)
    : INotificationHandler<ContactUpdatedDomainEvent>
{
    public async ValueTask Handle(ContactUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            ContactActivityLog.Create(
                notification.ContactId,
                "Updated",
                UpdateActivityDescription.Compose("Contact updated", notification.ChangedFields),
                notification.OccurredOnUtc),
            cancellationToken);
}
