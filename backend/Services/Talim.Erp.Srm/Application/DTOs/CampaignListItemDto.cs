namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>What a page of campaigns shows: the type reference, the period dates and the status, alongside the
/// name and manager. The type is a scalar FK on the campaign, so naming it joins nothing.</summary>
public sealed record CampaignListItemDto(
    Guid Id,
    string Name,
    CatalogueRefDto CampaignType,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    CatalogueRefDto Status,
    UserRefDto? Manager,
    DateTimeOffset CreatedOnUtc);
