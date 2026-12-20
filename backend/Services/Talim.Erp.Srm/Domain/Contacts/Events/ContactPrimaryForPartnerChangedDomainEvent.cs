using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Events;

/// <summary>
/// Raised when a contact becomes, or stops being, a partner's primary contact.
/// <para>
/// <see cref="PartnerId"/> is the partner the decision belongs to — on a clear it is the partner being left, not
/// the one being joined, because that is whose activity log records the change. <see cref="ContactId"/> is the
/// contact now holding the marker, and is **null when the marker was dropped**, matching how the partner-side
/// event read before the marker moved here.
/// </para>
/// <para>
/// The contact raises it although the partner's log is the one a reader consults for this decision: the marker
/// lives on the contact, and moving where a column is stored must not move where the decision is recorded.
/// </para>
/// </summary>
public sealed class ContactPrimaryForPartnerChangedDomainEvent : DomainEventBase
{
    public ContactPrimaryForPartnerChangedDomainEvent(
        Guid contactId,
        Guid partnerId,
        Guid? primaryContactId,
        DateTimeOffset occurredOnUtc,
        Guid? supersededByContactId = null)
        : base(occurredOnUtc)
    {
        ContactId = contactId;
        PartnerId = partnerId;
        PrimaryContactId = primaryContactId;
        SupersededByContactId = supersededByContactId;
    }

    /// <summary>The contact whose marker changed.</summary>
    public Guid ContactId { get; }

    /// <summary>The partner the marker names — on a clear, the partner being left.</summary>
    public Guid PartnerId { get; }

    /// <summary>The contact now primary for that partner, or null when the marker was dropped.</summary>
    public Guid? PrimaryContactId { get; }

    /// <summary>
    /// On a clear that is one half of a handover, the contact taking the marker. Null when the clear stands alone
    /// (a request naming no contact, or a contact leaving its partner).
    /// <para>
    /// It exists so the partner's log records the handover as **one** decision. Moving the marker from A to B takes
    /// two aggregates and therefore two events, both carrying the command's single <c>nowUtc</c> — so a partner row
    /// from each would read "cleared" and "set to B" at the identical instant, with no ordering able to recover
    /// which is current. The superseded half yields the partner row to the set that follows; both contacts still
    /// log their own marker move, because the decision is what gets deduplicated, not the facts.
    /// </para>
    /// </summary>
    public Guid? SupersededByContactId { get; }
}
