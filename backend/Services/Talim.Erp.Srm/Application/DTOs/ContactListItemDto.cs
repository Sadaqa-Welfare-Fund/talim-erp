namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// What a page of contacts shows. Carries the country but not the languages: the country is a scalar column
/// on the contact, so naming it joins nothing, while resolving language names would reach into the link table
/// for every row — work the list result does not show.
/// </summary>
public sealed record ContactListItemDto(
    Guid Id,
    string Name,
    string? JobTitle,
    CatalogueRefDto? City,
    CatalogueRefDto? Country,
    string Email,
    string Phone,
    CatalogueRefDto? PreferredChannel,
    CatalogueRefDto? ContactType,
    bool IsActive,
    PartnerRefDto? Partner,
    DateTimeOffset CreatedOnUtc);
