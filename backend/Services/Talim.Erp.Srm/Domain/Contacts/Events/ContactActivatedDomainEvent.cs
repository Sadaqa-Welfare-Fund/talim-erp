using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Events;

public sealed class ContactActivatedDomainEvent : DomainEventBase
{
    public ContactActivatedDomainEvent(Guid contactId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ContactId = contactId;
    }

    public Guid ContactId { get; }
}
