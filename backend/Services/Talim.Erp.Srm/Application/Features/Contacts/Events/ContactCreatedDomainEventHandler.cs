using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Events;

namespace Talim.Erp.Srm.Application.Features.Contacts.Events;

/// <summary>
/// Appends the `Created` row to the contact's activity log, mirroring the Partner/Campaign/Project created
/// handlers. The write commits atomically with the create via TransactionBehavior; <c>OccurredOnUtc</c> is the
/// event's timestamp, so the domain reads no clock. A domain event and its handler are one unit (the Mediator
/// generator fails the build for an event without a handler).
/// </summary>
public sealed class ContactCreatedDomainEventHandler(IContactActivityLogRepository log)
    : INotificationHandler<ContactCreatedDomainEvent>
{
    public async ValueTask Handle(ContactCreatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            ContactActivityLog.Create(notification.ContactId, "Created", "Contact created.", notification.OccurredOnUtc),
            cancellationToken);
}
