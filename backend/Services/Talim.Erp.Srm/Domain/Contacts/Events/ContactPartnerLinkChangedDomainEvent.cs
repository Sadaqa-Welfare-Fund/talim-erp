using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Events;

/// <summary>Raised when a contact's partner link changes. <see cref="PartnerId"/> is the new partner, or null when
/// the contact is unlinked.</summary>
public sealed class ContactPartnerLinkChangedDomainEvent : DomainEventBase
{
    public ContactPartnerLinkChangedDomainEvent(Guid contactId, Guid? partnerId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ContactId = contactId;
        PartnerId = partnerId;
    }

    public Guid ContactId { get; }
    public Guid? PartnerId { get; }
}
