using Ardalis.SmartEnum;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.Features.Contacts.Mappers;

/// <summary>
/// Feature-local mapper for Contact. The database-backed catalogue references (country, languages) are carried
/// and projected as ids plus the names the handler resolved; the SmartEnums project their own code and display
/// name.
/// <para>
/// The write-side converters here resolve one value each. There is deliberately no construction bag: the
/// aggregate's factory takes an explicit required core and its focused setters take the rest, which is what
/// lets create and update diverge.
/// </para>
/// </summary>
internal static class ContactMappers
{
    private static CatalogueRefDto Ref(ICatalogue c) => new(c.Id, c.DisplayName);

    /// A database-catalogue reference: the Guid as the id (what a write sends back) plus its resolved name.
    private static CatalogueRefDto CatalogueRef(Guid id, ContactCatalogueNames names) =>
        new(id.ToString(), names.NameFor(id));

    private static IReadOnlyCollection<CatalogueRefDto> CatalogueRefs(
        IEnumerable<Guid> ids, ContactCatalogueNames names) =>
        ids.Select(id => CatalogueRef(id, names)).ToList();

    /// <summary>A catalogue reference that may be absent. Null in, null out — an id nobody supplied has no
    /// name to resolve, and inventing an empty reference would put a blank chip on every screen.</summary>
    private static CatalogueRefDto? CatalogueRef(Guid? id, ContactCatalogueNames names) =>
        id is { } value ? CatalogueRef(value, names) : null;

    /// <summary>The SmartEnum equivalent. Named apart from <c>Ref</c> because nullability alone does not
    /// distinguish an overload for a reference type.</summary>
    private static CatalogueRefDto? RefOrNull(ICatalogue? c) =>
        c is null ? null : new CatalogueRefDto(c.Id, c.DisplayName);

    /// <summary>The wire projection of an absent reference.</summary>
    private static CatalogueItemResponse? ItemOrNull(CatalogueRefDto? r) =>
        r is null ? null : new CatalogueItemResponse(r.Id, r.Name);

    // ── Domain → DTO ──────────────────────────────────────────────────────────
    // The names arrive as an argument rather than being fetched here: a mapper that reaches for a repository
    // stops being a projection.

    public static ContactDto ToDto(ContactAggregate contact, ContactCatalogueNames names) => new(
        contact.Id,
        contact.Name,
        contact.JobTitle,
        CatalogueRef(contact.CityId, names),
        CatalogueRef(contact.CountryId, names),
        contact.Email.Value,
        contact.Phone.Value,
        contact.Whatsapp?.Value,
        contact.EmergencyContact?.Value,
        RefOrNull(contact.PreferredChannel),
        RefOrNull(contact.ContactType),
        contact.IsActive,
        CatalogueRefs(contact.LanguageIds, names),
        contact.AdditionalEmails.Select(e => e.Value).ToList(),
        contact.AdditionalPhones.Select(p => p.Value).ToList(),
        PartnerRef(contact.PartnerId, names),
        contact.CreatedOnUtc,
        contact.CreatedBy,
        contact.LastModifiedOnUtc,
        contact.LastModifiedBy,
        CatalogueRefs(contact.TagIds, names));

    public static ContactListItemDto ToListItemDto(ContactAggregate contact, ContactCatalogueNames names) => new(
        contact.Id,
        contact.Name,
        contact.JobTitle,
        CatalogueRef(contact.CityId, names),
        CatalogueRef(contact.CountryId, names),
        contact.Email.Value,
        contact.Phone.Value,
        RefOrNull(contact.PreferredChannel),
        RefOrNull(contact.ContactType),
        contact.IsActive,
        PartnerRef(contact.PartnerId, names),
        contact.CreatedOnUtc);

    // ── DTO → wire response ───────────────────────────────────────────────────

    public static ContactResponse ToResponse(ContactDto dto) => new(
        dto.Id,
        dto.Name,
        dto.JobTitle,
        ItemOrNull(dto.City),
        ItemOrNull(dto.Country),
        dto.Email,
        dto.Phone,
        dto.Whatsapp,
        dto.EmergencyContact,
        ItemOrNull(dto.PreferredChannel),
        ItemOrNull(dto.ContactType),
        dto.IsActive,
        Items(dto.Languages),
        dto.AdditionalEmails,
        dto.AdditionalPhones,
        PartnerRefResponse(dto.Partner),
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy,
        Items(dto.Tags));

    public static ContactListItemResponse ToListItemResponse(ContactListItemDto dto) => new(
        dto.Id,
        dto.Name,
        dto.JobTitle,
        ItemOrNull(dto.City),
        ItemOrNull(dto.Country),
        dto.Email,
        dto.Phone,
        ItemOrNull(dto.PreferredChannel),
        ItemOrNull(dto.ContactType),
        dto.IsActive,
        PartnerRefResponse(dto.Partner),
        dto.CreatedOnUtc);

    public static ContactStatisticsResponse ToStatisticsResponse(ContactStatisticsDto dto) => new(
        dto.Total,
        dto.Active,
        dto.LinkedToPartner,
        dto.PrimaryForPartner,
        dto.WhatsappReachable,
        dto.EmergencyContactOnFile,
        Buckets(dto.ByContactType),
        Buckets(dto.ByPreferredChannel),
        Buckets(dto.ByCountry),
        Buckets(dto.WithLanguage));

    /// <summary>Order is carried through as given: the handler decided it — member order for a closed axis,
    /// count descending for an open one — and re-sorting here would silently override that.</summary>
    private static IReadOnlyList<StatisticCountResponse> Buckets(IReadOnlyList<StatisticCountDto> buckets) =>
        [.. buckets.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))];

    /// <summary>The linked partner as a reference, or null when the contact is unlinked. The name comes from
    /// the same map as the catalogue names — the resolver folded it in — so this reaches for nothing.</summary>
    private static PartnerRefDto? PartnerRef(Guid? partnerId, ContactCatalogueNames names) =>
        partnerId is { } id ? new PartnerRefDto(id, names.NameFor(id)) : null;

    private static PartnerRefResponse? PartnerRefResponse(PartnerRefDto? r) =>
        r is null ? null : new PartnerRefResponse(r.Id, r.Name);

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);

    private static IReadOnlyCollection<CatalogueItemResponse> Items(IEnumerable<CatalogueRefDto> refs) =>
        refs.Select(Item).ToList();

    // ── Primitive → domain ────────────────────────────────────────────────────
    // Throwing conversions are intentional: an invalid code or format throws, and DomainExceptionBehavior turns
    // it into Result.Invalid. The stateless rules run in the validator first, so these throw only for a caller
    // that bypassed the pipeline.

    public static EmailAddress ToEmail(string email) => EmailAddress.Create(email);

    public static PhoneNumber ToPhone(string phone) => PhoneNumber.Create(phone);

    public static EmailAddress? ToOptionalEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : EmailAddress.Create(email);

    public static PhoneNumber? ToOptionalPhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : PhoneNumber.Create(phone);

    public static List<EmailAddress>? ToEmails(IReadOnlyList<string>? emails) =>
        emails?.Select(EmailAddress.Create).ToList();

    public static List<PhoneNumber>? ToPhones(IReadOnlyList<string>? phones) =>
        phones?.Select(PhoneNumber.Create).ToList();

    public static ContactType? ToContactType(string? contactType) =>
        string.IsNullOrWhiteSpace(contactType) ? null : SmartEnum<ContactType>.FromName(contactType, ignoreCase: true);

    /// <summary>An omitted preferred channel stays absent. It used to resolve to Email — a preference nobody
    /// expressed, over two channels every contact happens to carry.</summary>
    public static ContactChannel? ToPreferredChannel(string? channel) => Resolve<ContactChannel>(channel);

    private static TEnum? Resolve<TEnum>(string? name) where TEnum : SmartEnum<TEnum> =>
        string.IsNullOrWhiteSpace(name) ? null : SmartEnum<TEnum>.FromName(name, ignoreCase: true);
}
