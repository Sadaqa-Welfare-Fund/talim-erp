namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A campaign as a response carries it. The type reference travels as <see cref="CatalogueRefDto"/> —
/// `{ id, name }`, the id being the CampaignTypes row Guid — and the status as `{ id, name }` from its
/// SmartEnum. The period is flattened to its two dates.
/// </summary>
public sealed record CampaignDto(
    Guid Id,
    string Name,
    string? Description,
    CatalogueRefDto CampaignType,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    CatalogueRefDto Status,
    UserRefDto? Manager,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueRefDto> Tags);
