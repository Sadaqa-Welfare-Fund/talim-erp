namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// Body for <c>PUT /api/contacts/{id}</c> — a full replace: the supplied values become the contact's complete
/// profile, and an omitted optional value clears it.
/// <para>
/// <c>PreferredChannel</c> is optional here, like at create, and accepts all three channels. An absent value
/// clears the preference.
/// </para>
/// <para>
/// Activeness is absent by design: it moves through <c>POST /api/contacts/{id}/active</c>.
/// </para>
/// <para>
/// <c>TagIds</c> replaces the tags too — omitted clears them. At most 50; a retired tag the contact already
/// carries may be kept, never newly added.
/// </para>
/// </summary>
public sealed record UpdateContactRequest(
    string Name,
    string? PreferredChannel = null,
    string? ContactType = null,
    string? Email = null,
    string? Phone = null,
    Guid? CountryId = null,
    Guid? CityId = null,
    string? JobTitle = null,
    string? Whatsapp = null,
    string? EmergencyContact = null,
    IReadOnlyList<Guid>? LanguageIds = null,
    IReadOnlyList<string>? AdditionalEmails = null,
    IReadOnlyList<string>? AdditionalPhones = null,
    Guid? PartnerId = null,
    IReadOnlyList<Guid>? TagIds = null);
