using Ardalis.SmartEnum;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Mappers;

/// <summary>
/// Feature-local mapper for Campaign. The database-backed type reference is projected as its id (the Guid) plus
/// the name the handler resolved; the status projects its own SmartEnum code and display name. The write-side
/// converters resolve one value each — there is no construction bag, the aggregate's factory takes an explicit
/// core and its setters take the rest.
/// </summary>
internal static class CampaignMappers
{
    private static CatalogueRefDto Ref(ICatalogue c) => new(c.Id, c.DisplayName);

    private static CatalogueRefDto CatalogueRef(Guid id, CampaignCatalogueNames names) =>
        new(id.ToString(), names.NameFor(id));

    private static IReadOnlyCollection<CatalogueRefDto> CatalogueRefs(
        IEnumerable<Guid> ids, CampaignCatalogueNames names) =>
        ids.Select(id => CatalogueRef(id, names)).ToList();

    // ── Domain → DTO ──────────────────────────────────────────────────────────

    public static CampaignDto ToDto(CampaignAggregate campaign, CampaignCatalogueNames names) => new(
        campaign.Id,
        campaign.Name,
        campaign.Description,
        CatalogueRef(campaign.CampaignTypeId, names),
        campaign.Period.StartDate,
        campaign.Period.EndDate,
        Ref(campaign.Status),
        UserRef(campaign.ManagerUserId, names),
        campaign.CreatedOnUtc,
        campaign.CreatedBy,
        campaign.LastModifiedOnUtc,
        campaign.LastModifiedBy,
        CatalogueRefs(campaign.TagIds, names));

    public static CampaignListItemDto ToListItemDto(CampaignAggregate campaign, CampaignCatalogueNames names) => new(
        campaign.Id,
        campaign.Name,
        CatalogueRef(campaign.CampaignTypeId, names),
        campaign.Period.StartDate,
        campaign.Period.EndDate,
        Ref(campaign.Status),
        UserRef(campaign.ManagerUserId, names),
        campaign.CreatedOnUtc);

    // ── DTO → wire response ───────────────────────────────────────────────────

    public static CampaignResponse ToResponse(CampaignDto dto) => new(
        dto.Id,
        dto.Name,
        dto.Description,
        Item(dto.CampaignType),
        dto.StartDate,
        dto.EndDate,
        Item(dto.Status),
        Item(dto.Manager),
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy,
        [.. dto.Tags.Select(Item)]);

    public static CampaignListItemResponse ToListItemResponse(CampaignListItemDto dto) => new(
        dto.Id,
        dto.Name,
        Item(dto.CampaignType),
        dto.StartDate,
        dto.EndDate,
        Item(dto.Status),
        Item(dto.Manager),
        dto.CreatedOnUtc);

    public static CampaignStatisticsResponse ToStatisticsResponse(CampaignStatisticsDto dto) => new(
        dto.Total,
        [.. dto.ByStatus.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))]);

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);

    /// <summary>The campaign's manager — optional, named from the same map as the catalogue references.
    /// <c>NameFor</c> falls back to the id when the mirror has no row.</summary>
    private static UserRefDto? UserRef(Guid? id, CampaignCatalogueNames names) =>
        id is { } v ? new UserRefDto(v, names.NameFor(v)) : null;

    private static UserRefResponse? Item(UserRefDto? r) => r is null ? null : new(r.Id, r.Name);

    // ── Primitive → domain ────────────────────────────────────────────────────
    // Throwing conversions are intentional: an invalid period or status code throws, and DomainExceptionBehavior
    // turns it into Result.Invalid. The stateless rules run in the validator first, so these throw only for a
    // caller that bypassed the pipeline.

    public static CampaignPeriod ToPeriod(DateTimeOffset startDate, DateTimeOffset endDate) =>
        CampaignPeriod.Create(startDate, endDate);

    public static CampaignStatus? ToStatus(string? status) =>
        string.IsNullOrWhiteSpace(status) ? null : SmartEnum<CampaignStatus>.FromName(status, ignoreCase: true);
}
