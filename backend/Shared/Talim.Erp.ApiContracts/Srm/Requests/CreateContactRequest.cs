namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// One contact within a submission.
/// <para>
/// <c>PreferredChannel</c> is optional and restricted to <c>Email</c> or <c>Phone</c> at create — the two
/// channels every contact carries. WhatsApp becomes selectable once a number exists, which is an update.
/// Omitting it leaves the contact with no preference.
/// </para>
/// <para>
/// <c>PartnerId</c> lives on the item rather than the envelope. The route is not partner-scoped, and a contact
/// may legitimately belong to no partner at all.
/// </para>
/// <para>
/// <c>TagIds</c>: at most 50 per entry; each must exist and be active.
/// </para>
/// </summary>
public sealed record CreateContactItem(
    string Name,
    string? ContactType = null,
    string? Email = null,
    string? Phone = null,
    Guid? CountryId = null,
    Guid? CityId = null,
    string? JobTitle = null,
    string? Whatsapp = null,
    string? EmergencyContact = null,
    string? PreferredChannel = null,
    IReadOnlyList<Guid>? LanguageIds = null,
    IReadOnlyList<string>? AdditionalEmails = null,
    IReadOnlyList<string>? AdditionalPhones = null,
    Guid? PartnerId = null,
    IReadOnlyList<Guid>? TagIds = null);

/// <summary>
/// Body for <c>POST /api/contacts</c>. Creates one contact or several.
/// <para>
/// <strong>All-or-nothing.</strong> Either every entry is created or none is. A refusal names the entry that
/// caused it — <c>Contacts[2].Email</c>, not <c>Email</c> — so a client rendering one row per contact can put
/// each message on the row responsible.
/// </para>
/// <para>
/// A request carrying one contact is not a special case: it takes the same shape and follows the same rules as
/// one carrying twenty. There is no separate single-create operation.
/// </para>
/// <para>
/// A wrapper rather than a bare top-level array, matching <c>CreatePartnerAssessmentRatingRequest</c> — an
/// envelope leaves room for request-level fields later without a breaking change, and reads unambiguously in
/// an OpenAPI document.
/// </para>
/// </summary>
public sealed record CreateContactRequest(IReadOnlyList<CreateContactItem>? Contacts);
