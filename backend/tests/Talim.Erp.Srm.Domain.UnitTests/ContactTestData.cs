using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>Shared valid Contact construction — the required core (name, email, phone) plus a location and
/// contact type, which are optional on the aggregate but filled in here so a caller not exercising the
/// optional profile gets the old, fully-populated shape. Apply the aggregate's focused setters to vary it.
/// </summary>
internal static class ContactTestData
{
    public static readonly Guid DefaultCountryId = Guid.NewGuid();
    public static readonly Guid DefaultCityId = Guid.NewGuid();
    public static readonly DateTimeOffset DefaultNow = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static Contact ValidContact(
        string name = "Amina Yusuf",
        DateTimeOffset? nowUtc = null,
        ContactChannel? preferredChannel = null,
        bool isActive = true)
    {
        var contact = Contact.Create(name, nowUtc ?? DefaultNow, ValidEmail(), ValidPhone());
        contact.SetLocation(DefaultCountryId, DefaultCityId);

        contact.SetContactType(ContactType.Primary);
        contact.SetChannels(ValidEmail(), ValidPhone(), null, null, preferredChannel ?? ContactChannel.Email);

        // A contact is born active; deactivate for the inactive fixtures the filter/list tests need.
        if (!isActive)
        {
            contact.Deactivate(DateTimeOffset.UtcNow);
        }

        return contact;
    }

    /// <summary>A contact carrying only what is required — no location, no type, no channel. Exists so that
    /// tests of the optional state cannot accidentally be written against a fixture that fills everything
    /// in.</summary>
    public static Contact MinimalContact(string name = "Amina Yusuf", DateTimeOffset? nowUtc = null) =>
        Contact.Create(name, nowUtc ?? DefaultNow, ValidEmail(), ValidPhone());

    public static EmailAddress ValidEmail() => EmailAddress.Create("amina@acme.org");

    public static PhoneNumber ValidPhone() => PhoneNumber.Create("+254700000000");

    public static PhoneNumber ValidWhatsapp() => PhoneNumber.Create("+254711111111");
}
