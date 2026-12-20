namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A project as a response carries it. The catalogue references (type, country, currency) travel as
/// { id, name }, and so do the campaign and the partner — both cross-aggregate, both named all the same, because
/// an id alone cannot be displayed. Status and priority carry their SmartEnum { id, name }. The manager stays a
/// bare id: it names a user in the Identity service, not a row this module can look up. Money amounts are absent
/// (born computed later).</summary>
public sealed record ProjectDto(
    Guid Id,
    string Code,
    int Year,
    string Title,
    string? Description,
    CatalogueRefDto? City,
    CatalogueRefDto ProjectType,
    CampaignRefDto Campaign,
    PartnerRefDto Partner,
    CatalogueRefDto Country,
    CatalogueRefDto Currency,
    decimal ExchangeRateToBase,
    DateTimeOffset StartDate,
    DateTimeOffset? EndDate,
    bool IsOngoing,
    CatalogueRefDto Priority,
    CatalogueRefDto Status,
    bool IsPaused,
    bool IsDelayed,
    string? PauseReason,
    UserRefDto? PausedBy,
    DateTimeOffset? PausedOnUtc,
    UserRefDto? Manager,
    int? TargetQty,
    int? BeneficiaryCount,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueRefDto> Tags);
