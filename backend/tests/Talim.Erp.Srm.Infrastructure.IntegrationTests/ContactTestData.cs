using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>Shared Contact construction plus the catalogue rows a contact's foreign keys demand. Every
/// reference is an FK, so a contact cannot be written until its country (and any language) exists.</summary>
internal static class ContactTestData
{
    public static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static ContactAggregate ValidContact(
        Guid countryId,
        Guid cityId,
        string name = "Amina Yusuf",
        ContactType? contactType = null,
        ContactChannel? preferredChannel = null,
        bool isActive = true)
    {
        var contact = ContactAggregate.Create(name, Now, ValidEmail(), ValidPhone());
        contact.SetLocation(countryId, cityId);

        contact.SetContactType(contactType ?? ContactType.Primary);
        // Defaults to Email — the channel every contact carries — so a caller not naming one keeps the
        // pre-optional behaviour. A caller wanting a real null preference uses MinimalContact instead: this
        // fixture always types and channels the contact, by design.
        contact.SetChannels(ValidEmail(), ValidPhone(), null, null, preferredChannel ?? ContactChannel.Email);

        if (!isActive)
        {
            contact.Deactivate(DateTimeOffset.UtcNow);
        }

        return contact;
    }

    /// <summary>Only the required core — no location, no type, no channel. Used by the statistics and
    /// persistence tests that must produce a real null in the database.</summary>
    public static ContactAggregate MinimalContact(string name = "Amina Yusuf") =>
        ContactAggregate.Create(name, Now, ValidEmail(), ValidPhone());

    /// <summary>The required core plus a location. Used by persistence tests that need a row whose foreign
    /// keys resolve, without pulling in the type/channel that <see cref="ValidContact"/> always sets.</summary>
    public static ContactAggregate MinimalContact(Guid countryId, Guid cityId, string name = "Amina Yusuf")
    {
        var contact = ContactAggregate.Create(name, Now, ValidEmail(), ValidPhone());
        contact.SetLocation(countryId, cityId);
        return contact;
    }

    public static EmailAddress ValidEmail() => EmailAddress.Create("amina@acme.org");

    public static PhoneNumber ValidPhone() => PhoneNumber.Create("+254700000000");

    public static PhoneNumber ValidWhatsapp() => PhoneNumber.Create("+254711111111");

    /// <summary>Seeds a country and returns its id — the one catalogue row every contact requires.</summary>
    public static async Task<Guid> SeedCountryAsync(SrmDbContext context, string name = "Freedonia")
    {
        var country = Country.Create(name, TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        await context.SaveChangesAsync();
        return country.Id;
    }

    /// <summary>Seeds a city under the given country and returns its id — the second catalogue row every
    /// contact requires since the city became a reference; the pair must be coherent because the handlers'
    /// ExistsInCountryAsync check runs against the real database here.</summary>
    public static async Task<Guid> SeedCityAsync(SrmDbContext context, Guid countryId, string name = "Nairobi")
    {
        var city = City.Create(countryId, name);
        context.Cities.Add(city);
        await context.SaveChangesAsync();
        return city.Id;
    }

    public static async Task<Guid> SeedLanguageAsync(SrmDbContext context, string name = "Dothraki")
    {
        var language = Language.Create(name);
        context.Languages.Add(language);
        await context.SaveChangesAsync();
        return language.Id;
    }
}
