using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Events;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Domain.UnitTests;

// Replaces PartnerPrimaryContactTests: the marker moved from a pointer on the partner to a column on the
// contact, so the rules that were the partner's are now the contact's.
//
// The reported defect was that a contact could walk away from its partner while the partner still named it as
// primary — the pointer outlived the link, because nothing on the unlink path knew about it. Here the two facts
// live on one row and one aggregate, so leaving takes the marker along.
public class ContactPrimaryMarkerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static ContactAggregate Linked(Guid partnerId)
    {
        var contact = ContactAggregate.Create(
            "Felipe", Now,
            EmailAddress.Create("felipe@acme.org"), PhoneNumber.Create("+5511999999999"));
        contact.SetLocation(Guid.NewGuid(), Guid.NewGuid());
        contact.SetContactType(ContactType.Primary);
        contact.LinkToPartner(partnerId, Now);
        return contact;
    }

    private static ContactAggregate Primary(Guid partnerId)
    {
        var contact = Linked(partnerId);
        contact.MarkPrimaryFor(partnerId, Now);
        contact.ClearDomainEvents();
        return contact;
    }

    // ── The reported bug ─────────────────────────────────────────────────────

    [Fact]
    public void UnlinkingAPrimaryContact_DropsTheMarker()
    {
        var foundation = Guid.NewGuid();
        var felipe = Primary(foundation);

        felipe.LinkToPartner(null, Now);

        Assert.Null(felipe.PartnerId);
        Assert.Null(felipe.PrimaryForPartnerId);
    }

    [Fact]
    public void MovingAPrimaryContactToAnotherPartner_DropsTheMarker()
    {
        var foundation = Guid.NewGuid();
        var competitor = Guid.NewGuid();
        var felipe = Primary(foundation);

        felipe.LinkToPartner(competitor, Now);

        Assert.Equal(competitor, felipe.PartnerId);
        Assert.Null(felipe.PrimaryForPartnerId);
    }

    // The event names the partner being LEFT — read after the assignment it would name the new one, or none,
    // and the activity row would land on the wrong partner's log.
    [Fact]
    public void TheClearedEvent_NamesThePartnerBeingLeft()
    {
        var foundation = Guid.NewGuid();
        var competitor = Guid.NewGuid();
        var felipe = Primary(foundation);

        felipe.LinkToPartner(competitor, Now);

        var cleared = Assert.Single(
            felipe.DomainEvents.OfType<ContactPrimaryForPartnerChangedDomainEvent>());
        Assert.Equal(foundation, cleared.PartnerId);
        Assert.Null(cleared.PrimaryContactId);
    }

    [Fact]
    public void UnlinkingANonPrimaryContact_RaisesNoMarkerEvent()
    {
        var contact = Linked(Guid.NewGuid());
        contact.ClearDomainEvents();

        contact.LinkToPartner(null, Now);

        Assert.DoesNotContain(contact.DomainEvents, e => e is ContactPrimaryForPartnerChangedDomainEvent);
    }

    // ── Marking ──────────────────────────────────────────────────────────────

    [Fact]
    public void MarkPrimaryFor_SetsTheMarkerAndRaisesTheEvent()
    {
        var foundation = Guid.NewGuid();
        var contact = Linked(foundation);
        contact.ClearDomainEvents();

        contact.MarkPrimaryFor(foundation, Now);

        Assert.Equal(foundation, contact.PrimaryForPartnerId);
        var raised = Assert.Single(contact.DomainEvents.OfType<ContactPrimaryForPartnerChangedDomainEvent>());
        Assert.Equal(foundation, raised.PartnerId);
        Assert.Equal(contact.Id, raised.PrimaryContactId);
    }

    // The database agrees at commit; the aggregate refuses first so the caller gets a business-rule violation
    // rather than a driver error at the end of the transaction.
    [Fact]
    public void MarkingForAPartnerItIsNotLinkedTo_IsRejected()
    {
        var contact = Linked(Guid.NewGuid());

        Assert.Throws<BusinessRuleViolationException>(() => contact.MarkPrimaryFor(Guid.NewGuid(), Now));
        Assert.Null(contact.PrimaryForPartnerId);
    }

    [Fact]
    public void MarkingAnUnlinkedContact_IsRejected()
    {
        var contact = ContactAggregate.Create(
            "Amina", Now,
            EmailAddress.Create("amina@acme.org"), PhoneNumber.Create("+254700000000"));
        contact.SetContactType(ContactType.Primary);

        Assert.Throws<BusinessRuleViolationException>(() => contact.MarkPrimaryFor(Guid.NewGuid(), Now));
    }

    [Fact]
    public void MarkingTheMarkerItAlreadyHolds_IsANoOp()
    {
        var foundation = Guid.NewGuid();
        var contact = Primary(foundation);

        contact.MarkPrimaryFor(foundation, Now);

        Assert.Empty(contact.DomainEvents.OfType<ContactPrimaryForPartnerChangedDomainEvent>());
    }

    // ── Clearing ─────────────────────────────────────────────────────────────

    [Fact]
    public void ClearPrimaryMarker_DropsItAndKeepsTheLink()
    {
        var foundation = Guid.NewGuid();
        var contact = Primary(foundation);

        contact.ClearPrimaryMarker(Now);

        Assert.Null(contact.PrimaryForPartnerId);
        Assert.Equal(foundation, contact.PartnerId);
        var cleared = Assert.Single(contact.DomainEvents.OfType<ContactPrimaryForPartnerChangedDomainEvent>());
        Assert.Equal(foundation, cleared.PartnerId);
        Assert.Null(cleared.PrimaryContactId);
    }

    [Fact]
    public void ClearingWhenUnmarked_IsANoOp()
    {
        var contact = Linked(Guid.NewGuid());
        contact.ClearDomainEvents();

        contact.ClearPrimaryMarker(Now);

        Assert.Empty(contact.DomainEvents);
    }

    // ── The type is a different thing ────────────────────────────────────────

    [Fact]
    public void ContactTypeAndMarkerAreIndependent()
    {
        var foundation = Guid.NewGuid();

        var typedPrimaryButUnmarked = Linked(foundation);
        Assert.Equal(ContactType.Primary, typedPrimaryButUnmarked.ContactType);
        Assert.Null(typedPrimaryButUnmarked.PrimaryForPartnerId);

        var markedButTypedOtherwise = Linked(foundation);
        markedButTypedOtherwise.SetContactType(ContactType.Technical);
        markedButTypedOtherwise.MarkPrimaryFor(foundation, Now);

        Assert.NotEqual(ContactType.Primary, markedButTypedOtherwise.ContactType);
        Assert.Equal(foundation, markedButTypedOtherwise.PrimaryForPartnerId);
    }
}
