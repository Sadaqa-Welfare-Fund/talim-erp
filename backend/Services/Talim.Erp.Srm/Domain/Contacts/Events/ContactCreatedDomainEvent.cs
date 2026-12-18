using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Events;

public sealed class ContactCreatedDomainEvent : DomainEventBase
{
    public ContactCreatedDomainEvent(Guid contactId, string name, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ContactId = contactId;
        Name = name;
    }

    public Guid ContactId { get; }
    public string Name { get; }
}
