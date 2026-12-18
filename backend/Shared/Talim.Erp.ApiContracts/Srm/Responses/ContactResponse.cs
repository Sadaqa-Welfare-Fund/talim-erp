namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// A contact as the API returns it. Catalogue references carry `{ id, name }` so a client renders the response
/// without holding the catalogue; for the country and the languages the id is the row Guid, and for the
/// SmartEnums (type, preferred channel) it is the code a write sends back. Activeness is a raw boolean.
/// </summary>
/// <summary>
/// A partner as another resource references it: id and name only. <c>Id</c> is the value a contact write sends
/// back as <c>partnerId</c>, so the value read is the value written and no separate id field travels beside
/// this object. Anything more about the partner is read from the partner's own endpoint.
/// </summary>
public sealed record PartnerRefResponse(Guid Id, string Name);

public sealed record ContactResponse(
    Guid Id,
    string Name,
    string? JobTitle,
    CatalogueItemResponse? City,
    CatalogueItemResponse? Country,
    string Email,
    string Phone,
    string? Whatsapp,
    string? EmergencyContact,
    CatalogueItemResponse? PreferredChannel,
    CatalogueItemResponse? ContactType,
    bool IsActive,
    IReadOnlyCollection<CatalogueItemResponse> Languages,
    IReadOnlyCollection<string> AdditionalEmails,
    IReadOnlyCollection<string> AdditionalPhones,
    PartnerRefResponse? Partner,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueItemResponse> Tags);

/// <summary>A contact as a list row shows it — the country but not the languages.</summary>
public sealed record ContactListItemResponse(
    Guid Id,
    string Name,
    string? JobTitle,
    CatalogueItemResponse? City,
    CatalogueItemResponse? Country,
    string Email,
    string Phone,
    CatalogueItemResponse? PreferredChannel,
    CatalogueItemResponse? ContactType,
    bool IsActive,
    PartnerRefResponse? Partner,
    DateTimeOffset CreatedOnUtc);
