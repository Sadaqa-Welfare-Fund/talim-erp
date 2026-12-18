using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Events;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class ContactTests
{
    private static readonly DateTimeOffset Now = ContactTestData.DefaultNow;

    [Fact]
    public void Create_InitializesRequiredCore()
    {
        var contact = ContactTestData.ValidContact();

        Assert.NotEqual(Guid.Empty, contact.Id);
        Assert.Equal("Amina Yusuf", contact.Name);
        Assert.Equal(ContactType.Primary, contact.ContactType);
        Assert.Equal(ContactTestData.DefaultCountryId, contact.CountryId);
        Assert.Equal(ContactTestData.DefaultCityId, contact.CityId);
        Assert.True(contact.IsActive);
    }

    [Fact]
    public void Create_TrimsName()
    {
        Assert.Equal("Amina", ContactTestData.ValidContact("  Amina  ").Name);
    }

    [Fact]
    public void Create_IsBornActive()
    {
        Assert.True(ContactTestData.ValidContact().IsActive);
    }

    [Fact]
    public void Deactivate_SetsInactive()
    {
        var contact = ContactTestData.ValidContact();
        contact.Deactivate(DateTimeOffset.UtcNow);
        Assert.False(contact.IsActive);
    }

    [Fact]
    public void Activate_SetsActive()
    {
        var contact = ContactTestData.ValidContact(isActive: false);
        contact.Activate(DateTimeOffset.UtcNow);
        Assert.True(contact.IsActive);
    }

    [Fact]
    public void Transitions_AreIdempotent()
    {
        var contact = ContactTestData.ValidContact();
        contact.Activate(DateTimeOffset.UtcNow);
        Assert.True(contact.IsActive);
        contact.Deactivate(DateTimeOffset.UtcNow);
        contact.Deactivate(DateTimeOffset.UtcNow);
        Assert.False(contact.IsActive);
    }

    [Fact]
    public void Deactivate_RaisesEvent()
    {
        var contact = ContactTestData.ValidContact(); // born active
        contact.ClearDomainEvents();

        contact.Deactivate(DateTimeOffset.UtcNow);

        Assert.Contains(contact.DomainEvents, e => e is Talim.Erp.Srm.Domain.Contacts.Events.ContactDeactivatedDomainEvent);
    }

    [Fact]
    public void ActivenessNoOp_RaisesNothing()
    {
        var contact = ContactTestData.ValidContact(); // already active
        contact.ClearDomainEvents();

        contact.Activate(DateTimeOffset.UtcNow); // no-op

        Assert.Empty(contact.DomainEvents);
    }

    [Fact]
    public void LinkToPartner_RaisesEvent_NoOpWhenSame()
    {
        var contact = ContactTestData.ValidContact();
        contact.ClearDomainEvents();
        var partnerId = Guid.NewGuid();

        contact.LinkToPartner(partnerId, DateTimeOffset.UtcNow);
        Assert.Contains(contact.DomainEvents, e => e is Talim.Erp.Srm.Domain.Contacts.Events.ContactPartnerLinkChangedDomainEvent);

        contact.ClearDomainEvents();
        contact.LinkToPartner(partnerId, DateTimeOffset.UtcNow); // same → no-op
        Assert.Empty(contact.DomainEvents);
    }

    [Fact]
    public void Create_RegistersDomainEvent_WithSuppliedTimestamp()
    {
        var contact = ContactTestData.ValidContact();

        var evt = Assert.Single(contact.DomainEvents);
        var created = Assert.IsType<ContactCreatedDomainEvent>(evt);
        Assert.Equal(contact.Id, created.ContactId);
        Assert.Equal("Amina Yusuf", created.Name);
        // The domain reads no clock: the event carries the timestamp the caller passed in.
        Assert.Equal(Now, created.OccurredOnUtc);
    }

    [Fact]
    public void Create_BlankName_Rejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => ContactTestData.ValidContact("   "));
    }

    // Create no longer takes a country or a city — both are applied afterwards through SetLocation, whose own
    // empty-guid rejection is covered in ContactUpdateTests (SetLocation_Empty*Id_Rejected) and, for the
    // null-vs-Guid.Empty distinction specifically, in ContactOptionalFieldsTests.
}
