using Ardalis.SmartEnum;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.Features.Partners.Mappers;

/// <summary>
/// Feature-local mapper for Partner. Catalogue references (country/language/program area) are carried and
/// projected as ids (reference-by-id). Address country is referenced by id.
/// </summary>
internal static class PartnerMappers
{
    private static CatalogueRefDto Ref(ICatalogue c) => new(c.Id, c.DisplayName);

    /// A database-catalogue reference: the Guid as the id (what a write sends back) plus its resolved name.
    private static CatalogueRefDto CatalogueRef(Guid id, PartnerCatalogueNames names) =>
        new(id.ToString(), names.NameFor(id));

    private static IReadOnlyCollection<CatalogueRefDto> CatalogueRefs(
        IEnumerable<Guid> ids, PartnerCatalogueNames names) =>
        ids.Select(id => CatalogueRef(id, names)).ToList();
    private static IReadOnlyCollection<CatalogueRefDto> Refs(IEnumerable<ICatalogue> items) =>
        items.Select(Ref).ToList();

    /// <summary>A catalogue reference that may be absent. Null in, null out — an id nobody supplied has no
    /// name to resolve, and inventing an empty reference would put a blank chip on every screen.</summary>
    private static CatalogueRefDto? CatalogueRef(Guid? id, PartnerCatalogueNames names) =>
        id is { } value ? CatalogueRef(value, names) : null;

    /// <summary>The SmartEnum equivalent. Named apart from <c>Ref</c> because nullability alone does not
    /// distinguish an overload for a reference type.</summary>
    private static CatalogueRefDto? RefOrNull(ICatalogue? c) =>
        c is null ? null : new CatalogueRefDto(c.Id, c.DisplayName);

    /// <summary>The wire projection of an absent reference.</summary>
    private static CatalogueItemResponse? ItemOrNull(CatalogueRefDto? r) =>
        r is null ? null : new CatalogueItemResponse(r.Id, r.Name);

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);

    /// <summary>An approval or MoU actor — optional until the transition happens, named from the same map as
    /// the catalogue references. <c>NameFor</c> falls back to the id when the mirror has no row.</summary>
    private static UserRefDto? UserRef(Guid? id, PartnerCatalogueNames names) =>
        id is { } v ? new UserRefDto(v, names.NameFor(v)) : null;

    private static UserRefResponse? Item(UserRefDto? r) => r is null ? null : new(r.Id, r.Name);

    /// <summary>The audit columns hold the acting user's id as a string. Anything that does not parse as one —
    /// a system write — names no actor rather than throwing.</summary>
    internal static Guid? AuditUserId(string? stamped) => Guid.TryParse(stamped, out var id) ? id : null;
    private static IReadOnlyCollection<CatalogueItemResponse> Items(IEnumerable<CatalogueRefDto> refs) =>
        refs.Select(Item).ToList();

    /// <summary>
    /// The primary contact, projected from the aggregate the resolver loaded. Null when the partner has none.
    /// The contact's country name was resolved into the same lookup as the partner's own countries, so this
    /// reaches for nothing. Preferred channel and contact type are SmartEnums, projected in memory.
    /// </summary>
    private static PrimaryContactDto? ToPrimaryContactDto(PartnerCatalogueNames names) =>
        names.PrimaryContact is not { } c
            ? null
            : new PrimaryContactDto(
                c.Id,
                c.Name,
                c.JobTitle,
                CatalogueRef(c.CityId, names),
                CatalogueRef(c.CountryId, names),
                c.Email.Value,
                c.Phone.Value,
                RefOrNull(c.PreferredChannel),
                RefOrNull(c.ContactType),
                c.IsActive,
                c.CreatedOnUtc);

    private static PrimaryContactResponse? ToPrimaryContactResponse(PrimaryContactDto? dto) =>
        dto is null
            ? null
            : new PrimaryContactResponse(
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
                dto.CreatedOnUtc);

    /// Domain → DTO
    /// <summary>Projects the aggregate plus the catalogue names the handler resolved. The names arrive as an
    /// argument rather than being fetched here: a mapper that reaches for a repository stops being a
    /// projection.</summary>
    public static PartnerDto ToDto(PartnerAggregate partner, PartnerCatalogueNames names) => new(
        partner.Id,
        partner.Name,
        partner.Website,
        partner.Email.Value,
        partner.Phone?.Value,
        ToAddressDto(partner.Address, names),
        CatalogueRef(partner.PartnerTypeId, names),
        Ref(partner.Status),
        Ref(partner.RiskLevel),
        Ref(partner.DueDiligenceStatus),
        partner.AssessmentScore,
        partner.MouSigned,
        partner.ApprovedForNewProjects,
        partner.RecommendationSummary,
        CatalogueRefs(partner.CountryIds, names),
        // Derived, not held by the partner — the resolver asked the contacts and put the ids here.
        CatalogueRefs(names.SpokenLanguageIds, names),
        CatalogueRefs(partner.ServedProgramAreaIds, names),
        partner.ProgramAreaJudgements
            .Select(pa => new PartnerProgramAreaDto(pa.ProgramAreaId.ToString(), names.NameFor(pa.ProgramAreaId), pa.Role.Name))
            .ToList(),
        CatalogueRefs(partner.RedFlagIds, names),
        partner.BankAccounts.Select(ToBankAccountDto).ToList(),
        ToPrimaryContactDto(names),
        partner.CreatedOnUtc,
        UserRef(AuditUserId(partner.CreatedBy), names),
        partner.LastModifiedOnUtc,
        UserRef(AuditUserId(partner.LastModifiedBy), names),
        partner.ApprovedOnUtc,
        UserRef(partner.ApprovedByUserId, names),
        partner.ApprovalReason,
        partner.MouSignedOnUtc,
        UserRef(partner.MouSignedByUserId, names),
        partner.DueDiligenceChangedOnUtc,
        UserRef(partner.DueDiligenceChangedByUserId, names),
        // Named from the same map as every catalogue — a retired tag still reads back with its name.
        CatalogueRefs(partner.TagIds, names));

    /// <summary>Projects a list item. Takes the same names bag, but the list resolves only the partner types —
    /// it references no other catalogue and joins no link table.</summary>
    public static PartnerListItemDto ToListItemDto(PartnerAggregate partner, PartnerCatalogueNames names) => new(
        partner.Id,
        partner.Name,
        ToAddressDto(partner.Address, names),
        CatalogueRef(partner.PartnerTypeId, names),
        Ref(partner.Status),
        Ref(partner.RiskLevel),
        Ref(partner.DueDiligenceStatus),
        partner.MouSigned,
        partner.ApprovedForNewProjects,
        partner.AssessmentScore,
        partner.CreatedOnUtc);

    /// Primitive → domain (write side)
    /// Resolution helpers shared by the write slices: a command's primitives become the aggregate's value
    /// objects and SmartEnums. They take the primitives rather than a command so they stay usable by any
    /// slice, whatever its own inbound shape. The throwing conversions are intentional — an invalid
    /// code/format surfaces as a domain exception mapped to a validation result by the pipeline.

    public static EmailAddress ToEmail(string email) => EmailAddress.Create(email);

    public static PhoneNumber ToPhone(string phone) => PhoneNumber.Create(phone);

    /// <summary>The city is optional — a country with no city is a legitimate partial address.</summary>
    public static Address ToAddress(
        string line1, string? line2, Guid? cityId, string? state, string? postalCode, Guid countryId) =>
        Address.Create(line1, line2, cityId, state, postalCode, countryId);

    public static ProgramAreaRole ToProgramAreaRole(string role) =>
        SmartEnum<ProgramAreaRole>.FromName(role, ignoreCase: true);

    private static List<TEnum> ResolveList<TEnum>(IReadOnlyList<string>? names) where TEnum : SmartEnum<TEnum> =>
        names is null ? [] : names.Select(n => SmartEnum<TEnum>.FromName(n, ignoreCase: true)).ToList();

    /// DTO → wire response
    public static PartnerResponse ToResponse(PartnerDto dto) => new(
        dto.Id,
        dto.Name,
        dto.Website,
        dto.Email,
        dto.Phone,
        ToAddressResponse(dto.Address),
        Item(dto.PartnerType),
        Item(dto.Status),
        Item(dto.RiskLevel),
        Item(dto.DueDiligenceStatus),
        dto.AssessmentScore,
        dto.MouSigned,
        dto.ApprovedForNewProjects,
        dto.RecommendationSummary,
        Items(dto.Countries),
        Items(dto.Languages),
        Items(dto.ServedProgramAreas),
        dto.ProgramAreaJudgements.Select(pa => new PartnerProgramAreaResponse(pa.Id, pa.Name, pa.Role)).ToList(),
        Items(dto.RedFlags),
        dto.BankAccounts.Select(ToBankAccountResponse).ToList(),
        ToPrimaryContactResponse(dto.PrimaryContact),
        dto.CreatedOnUtc,
        Item(dto.CreatedBy),
        dto.LastModifiedOnUtc,
        Item(dto.LastModifiedBy),
        dto.ApprovedOnUtc,
        Item(dto.ApprovedBy),
        dto.ApprovalReason,
        dto.MouSignedOnUtc,
        Item(dto.MouSignedBy),
        dto.DueDiligenceChangedOnUtc,
        Item(dto.DueDiligenceChangedBy),
        Items(dto.Tags));

    public static PartnerListItemResponse ToListItemResponse(PartnerListItemDto dto) => new(
        dto.Id,
        dto.Name,
        ToAddressResponse(dto.Address),
        Item(dto.PartnerType),
        Item(dto.Status),
        Item(dto.RiskLevel),
        Item(dto.DueDiligenceStatus),
        dto.MouSigned,
        dto.ApprovedForNewProjects,
        dto.AssessmentScore,
        dto.CreatedOnUtc);

    public static PartnerStatisticsResponse ToStatisticsResponse(PartnerStatisticsDto dto) => new(
        dto.Total,
        dto.Flagged,
        dto.MouSigned,
        dto.ApprovedForNewProjects,
        Buckets(dto.ByStatus),
        Buckets(dto.ByRiskLevel),
        Buckets(dto.ByDueDiligenceStatus),
        Buckets(dto.ByType),
        Buckets(dto.WithRedFlag),
        Buckets(dto.WithOperatingCountry));

    /// <summary>Order is carried through as given: the handler decided it — member order for a closed axis,
    /// count descending for an open one — and re-sorting here would silently override that.</summary>
    private static IReadOnlyList<StatisticCountResponse> Buckets(IReadOnlyList<StatisticCountDto> buckets) =>
        [.. buckets.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))];

    /// Static conversion helpers
    private static AddressDto? ToAddressDto(Address? address, PartnerCatalogueNames names) => address is null
        ? null
        : new AddressDto(address.Line1, address.Line2, CatalogueRef(address.CityId, names), address.State,
            address.PostalCode, CatalogueRef(address.CountryId, names));

    private static BankAccountDto ToBankAccountDto(BankAccount account) => new(
        account.AccountNo,
        account.AccountName,
        account.BankName,
        account.Branch,
        account.Address,
        account.SwiftCode,
        account.Iban,
        account.Currency,
        account.IsOfficial);

    private static AddressResponse? ToAddressResponse(AddressDto? address) => address is null
        ? null
        : new AddressResponse(address.Line1, address.Line2, ItemOrNull(address.City), address.State,
            address.PostalCode, Item(address.Country));

    private static BankAccountResponse ToBankAccountResponse(BankAccountDto account) => new(
        account.AccountNo,
        account.AccountName,
        account.BankName,
        account.Branch,
        account.Address,
        account.SwiftCode,
        account.Iban,
        account.Currency,
        account.IsOfficial);
}
