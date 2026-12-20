namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// A campaign as another resource references it: id and name only. <c>Id</c> is the value a project write sends
/// back as <c>campaignId</c>, so the value read is the value written and no separate id field travels beside
/// this object. Anything more about the campaign is read from the campaign's own endpoint.
/// </summary>
public sealed record CampaignRefResponse(Guid Id, string Name);

/// <summary>
/// A campaign as the API returns it. The type reference carries `{ id, name }` (the id being the CampaignTypes
/// row Guid) and the status carries `{ id, name }` from its SmartEnum (the id being the code a write sends
/// back). The period is flattened to its two dates.
/// </summary>
public sealed record CampaignResponse(
    Guid Id,
    string Name,
    string? Description,
    CatalogueItemResponse CampaignType,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    CatalogueItemResponse Status,
    UserRefResponse? Manager,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueItemResponse> Tags);

/// <summary>A campaign as a list row shows it.</summary>
public sealed record CampaignListItemResponse(
    Guid Id,
    string Name,
    CatalogueItemResponse CampaignType,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    CatalogueItemResponse Status,
    UserRefResponse? Manager,
    DateTimeOffset CreatedOnUtc);
