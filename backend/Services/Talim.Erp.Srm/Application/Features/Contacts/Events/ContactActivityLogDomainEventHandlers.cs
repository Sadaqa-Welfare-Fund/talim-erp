using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Events;

namespace Talim.Erp.Srm.Application.Features.Contacts.Events;

// Each logged Contact domain event appends one activity-log row, atomic with the change via TransactionBehavior.
// OccurredOnUtc is the event's timestamp, so the domain reads no clock. Profile edits are not logged.

public sealed class ContactActivatedDomainEventHandler(IContactActivityLogRepository log)
    : INotificationHandler<ContactActivatedDomainEvent>
{
    public async ValueTask Handle(ContactActivatedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ContactActivityLog.Create(n.ContactId, "Activated", "Contact activated.", n.OccurredOnUtc), ct);
}

public sealed class ContactDeactivatedDomainEventHandler(IContactActivityLogRepository log)
    : INotificationHandler<ContactDeactivatedDomainEvent>
{
    public async ValueTask Handle(ContactDeactivatedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ContactActivityLog.Create(n.ContactId, "Deactivated", "Contact deactivated.", n.OccurredOnUtc), ct);
}

public sealed class ContactPartnerLinkChangedDomainEventHandler(IContactActivityLogRepository log)
    : INotificationHandler<ContactPartnerLinkChangedDomainEvent>
{
    public async ValueTask Handle(ContactPartnerLinkChangedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(
            n.PartnerId is { } partnerId
                ? ContactActivityLog.Create(n.ContactId, "LinkedToPartner", $"Linked to partner {partnerId}.", n.OccurredOnUtc)
                : ContactActivityLog.Create(n.ContactId, "UnlinkedFromPartner", "Unlinked from its partner.", n.OccurredOnUtc),
            ct);
}

/// <summary>
/// The primary-contact decision belongs to the partner even though the marker lives on the contact, so this
/// writes **both** logs: the partner's, which is where a reader looks to answer "when did our main contact
/// change", and the contact's own. Moving where the column is stored must not move where the decision is
/// recorded.
/// <para>
/// On a clear the event's <c>PartnerId</c> is the partner being left, captured before the link was reassigned —
/// reading it afterwards would name the wrong partner, or none.
/// </para>
/// </summary>
public sealed class ContactPrimaryForPartnerChangedDomainEventHandler(
    IPartnerActivityLogRepository partnerLog,
    IContactActivityLogRepository contactLog)
    : INotificationHandler<ContactPrimaryForPartnerChangedDomainEvent>
{
    public async ValueTask Handle(ContactPrimaryForPartnerChangedDomainEvent n, CancellationToken ct)
    {
        // The superseded half of a handover yields the partner row to the set that follows, so A → B leaves ONE
        // PrimaryContactChanged naming B. Both events carry the command's single nowUtc, so two rows would read
        // "cleared" and "set to B" at the same instant and no ordering could say which is current. A clear that
        // supersedes nothing keeps its row — "this partner now has no primary" is a decision of its own.
        var supersededByAHandover = n.SupersededByContactId is not null;

        if (!supersededByAHandover)
        {
            await partnerLog.AddAsync(
                PartnerActivityLog.Create(
                    n.PartnerId,
                    "PrimaryContactChanged",
                    n.PrimaryContactId is { } id ? $"Primary contact set to {id}." : "Primary contact cleared.",
                    n.OccurredOnUtc),
                ct);
        }

        // The contact's own row always lands: losing the marker is a fact about the contact, and the handover
        // names its successor so the contact's timeline says where the marker went.
        await contactLog.AddAsync(
            n.PrimaryContactId is null
                ? ContactActivityLog.Create(
                    n.ContactId,
                    "PrimaryMarkerCleared",
                    n.SupersededByContactId is { } successor
                        ? $"No longer the primary contact of partner {n.PartnerId}; superseded by {successor}."
                        : $"No longer the primary contact of partner {n.PartnerId}.",
                    n.OccurredOnUtc)
                : ContactActivityLog.Create(
                    n.ContactId, "MarkedPrimary", $"Marked as the primary contact of partner {n.PartnerId}.",
                    n.OccurredOnUtc),
            ct);
    }
}
