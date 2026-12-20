using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Events;

public sealed class ContactDeactivatedDomainEvent : DomainEventBase
{
    public ContactDeactivatedDomainEvent(Guid contactId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ContactId = contactId;
    }

    public Guid ContactId { get; }
}
