namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A contact as a response carries it. Catalogue references travel as <see cref="CatalogueRefDto"/> —
/// `{ id, name }` — so a client reads the response without holding the catalogue.
/// </summary>
public sealed record ContactDto(
    Guid Id,
    string Name,
    string? JobTitle,
    CatalogueRefDto? City,
    CatalogueRefDto? Country,
    string Email,
    string Phone,
    string? Whatsapp,
    string? EmergencyContact,
    CatalogueRefDto? PreferredChannel,
    CatalogueRefDto? ContactType,
    bool IsActive,
    IReadOnlyCollection<CatalogueRefDto> Languages,
    IReadOnlyCollection<string> AdditionalEmails,
    IReadOnlyCollection<string> AdditionalPhones,
    PartnerRefDto? Partner,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueRefDto> Tags);
