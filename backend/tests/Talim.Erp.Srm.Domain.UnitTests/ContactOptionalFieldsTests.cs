using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The optional half of a contact. These deliberately go through ContactTestData.MinimalContact rather than
/// ValidContact, which fills every field — a fixture that always supplies a value is exactly how a change
/// like this ships with the new state untested.
/// </summary>
public class ContactOptionalFieldsTests
{
    private static readonly DateTimeOffset Now = ContactTestData.DefaultNow;

    [Fact]
    public void A_contact_can_be_born_without_a_type_or_a_channel()
    {
        var contact = ContactTestData.MinimalContact();

        Assert.Null(contact.ContactType);
        Assert.Null(contact.PreferredChannel);
        Assert.Equal("Amina Yusuf", contact.Name);
    }

    [Fact]
    public void The_channel_no_longer_defaults_to_email()
    {
        // The old factory resolved an omitted channel to Email. That was a choice nobody made, and the
        // partner risk-level work removed the same shape from this codebase.
        Assert.Null(ContactTestData.MinimalContact().PreferredChannel);
    }

    [Fact]
    public void A_type_can_be_set_and_cleared()
    {
        var contact = ContactTestData.MinimalContact();

        contact.SetContactType(ContactType.Finance);
        Assert.Equal(ContactType.Finance, contact.ContactType);

        contact.SetContactType(null);
        Assert.Null(contact.ContactType);
    }

    [Fact]
    public void A_null_preference_requires_nothing()
    {
        var contact = ContactTestData.MinimalContact();

        contact.SetChannels(
            ContactTestData.ValidEmail(), ContactTestData.ValidPhone(), whatsapp: null, emergency: null,
            preferred: null);

        Assert.Null(contact.PreferredChannel);
    }

    [Fact]
    public void Preferring_whatsapp_without_a_number_is_still_refused()
    {
        var contact = ContactTestData.MinimalContact();

        Assert.Throws<BusinessRuleViolationException>(() => contact.SetChannels(
            ContactTestData.ValidEmail(), ContactTestData.ValidPhone(), whatsapp: null, emergency: null,
            preferred: ContactChannel.WhatsApp));
    }

    [Fact]
    public void A_contact_can_be_born_with_no_location_at_all()
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now, ContactTestData.ValidEmail(), ContactTestData.ValidPhone());

        Assert.Null(contact.CountryId);
        Assert.Null(contact.CityId);
    }

    [Fact]
    public void A_country_on_its_own_is_legal()
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now, ContactTestData.ValidEmail(), ContactTestData.ValidPhone());

        contact.SetLocation(ContactTestData.DefaultCountryId, null);

        Assert.Equal(ContactTestData.DefaultCountryId, contact.CountryId);
        Assert.Null(contact.CityId);
    }

    [Fact]
    public void A_city_without_a_country_is_refused()
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now, ContactTestData.ValidEmail(), ContactTestData.ValidPhone());

        Assert.Throws<BusinessRuleViolationException>(
            () => contact.SetLocation(null, ContactTestData.DefaultCityId));
    }

    [Fact]
    public void An_empty_guid_is_invalid_input_not_an_absent_value()
    {
        // null means "nobody supplied one". Guid.Empty means "somebody supplied a broken one". The aggregate
        // keeps telling those apart.
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now, ContactTestData.ValidEmail(), ContactTestData.ValidPhone());

        Assert.ThrowsAny<ArgumentException>(() => contact.SetLocation(Guid.Empty, null));
        Assert.ThrowsAny<ArgumentException>(
            () => contact.SetLocation(ContactTestData.DefaultCountryId, Guid.Empty));
    }
}
