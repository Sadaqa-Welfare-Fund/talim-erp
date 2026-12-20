using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Projects.Mappers;

internal static class ProjectMappers
{
    private static CatalogueRefDto Ref(ICatalogue c) => new(c.Id, c.DisplayName);
    private static CatalogueRefDto Cat(Guid id, ProjectCatalogueNames names) => new(id.ToString(), names.NameFor(id));
    private static CatalogueRefDto? Cat(Guid? id, ProjectCatalogueNames names) => id is { } v ? Cat(v, names) : null;
    private static IReadOnlyCollection<CatalogueRefDto> Cats(IEnumerable<Guid> ids, ProjectCatalogueNames names) =>
        ids.Select(id => Cat(id, names)).ToList();

    public static ProjectDto ToDto(Project p, ProjectCatalogueNames names, DateTimeOffset nowUtc) => new(
        p.Id, p.Code, p.Year, p.Title, p.Description, Cat(p.CityId, names),
        Cat(p.ProjectTypeId, names), CampaignRef(p.CampaignId, names), PartnerRef(p.PartnerId, names),
        Cat(p.CountryId, names), Cat(p.CurrencyId, names),
        p.ExchangeRateToBase, p.Period.StartDate, p.Period.EndDate, p.IsOngoing, Ref(p.Priority), Ref(p.Status),
        p.IsPaused, p.IsDelayed(nowUtc), p.PauseReason, UserRef(p.PausedByUserId, names), p.PausedOnUtc,
        UserRef(p.ManagerUserId, names), p.TargetQty, p.BeneficiaryCount,
        p.CreatedOnUtc, p.CreatedBy, p.LastModifiedOnUtc, p.LastModifiedBy, Cats(p.TagIds, names));

    public static ProjectListItemDto ToListItemDto(Project p, ProjectCatalogueNames names, DateTimeOffset nowUtc) => new(
        p.Id, p.Code, p.Year, p.Title, Cat(p.ProjectTypeId, names),
        CampaignRef(p.CampaignId, names), PartnerRef(p.PartnerId, names), UserRef(p.ManagerUserId, names),
        Cat(p.CountryId, names),
        Ref(p.Priority), Ref(p.Status), p.IsPaused, p.IsDelayed(nowUtc), p.Period.StartDate, p.Period.EndDate, p.IsOngoing, p.CreatedOnUtc);

    public static ProjectResponse ToResponse(ProjectDto d) => new(
        d.Id, d.Code, d.Year, d.Title, d.Description, ItemOrNull(d.City),
        Item(d.ProjectType), Item(d.Campaign), Item(d.Partner), Item(d.Country), Item(d.Currency),
        d.ExchangeRateToBase, d.StartDate, d.EndDate, d.IsOngoing, Item(d.Priority), Item(d.Status),
        d.IsPaused, d.IsDelayed, d.PauseReason, Item(d.PausedBy), d.PausedOnUtc,
        Item(d.Manager), d.TargetQty, d.BeneficiaryCount,
        d.CreatedOnUtc, d.CreatedBy, d.LastModifiedOnUtc, d.LastModifiedBy, [.. d.Tags.Select(Item)]);

    public static ProjectListItemResponse ToListItemResponse(ProjectListItemDto d) => new(
        d.Id, d.Code, d.Year, d.Title, Item(d.ProjectType), Item(d.Campaign), Item(d.Partner), Item(d.Manager),
        Item(d.Country),
        Item(d.Priority), Item(d.Status), d.IsPaused, d.IsDelayed, d.StartDate, d.EndDate, d.IsOngoing, d.CreatedOnUtc);

    public static ProjectStatisticsResponse ToStatisticsResponse(ProjectStatisticsDto d) => new(
        d.GeneratedAt,
        d.Total,
        d.Paused,
        d.Delayed,
        d.Beneficiaries,
        d.TargetQuantity,
        Buckets(d.ByStatus),
        Buckets(d.ByPriority),
        Buckets(d.ByType),
        Buckets(d.ByCountry));

    /// <summary>Order is carried through as given: the handler decided it — member order for a closed axis,
    /// count descending for an open one — and re-sorting here would silently override that.</summary>
    private static IReadOnlyList<StatisticCountResponse> Buckets(IReadOnlyList<StatisticCountDto> buckets) =>
        [.. buckets.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))];

    /// <summary>The campaign the project runs under, as a reference. The name comes from the same map as the
    /// catalogue names — the resolver folded it in — so this reaches for nothing. Never null: a project has
    /// exactly one campaign.</summary>
    private static CampaignRefDto CampaignRef(Guid id, ProjectCatalogueNames names) => new(id, names.NameFor(id));

    /// <summary>The partner delivering the project, on the same terms and equally required.</summary>
    private static PartnerRefDto PartnerRef(Guid id, ProjectCatalogueNames names) => new(id, names.NameFor(id));

    /// <summary>The manager, or a transition actor — both optional, both named from the same map. <c>NameFor</c>
    /// falls back to the id when the mirror has no row, so this never has to decide what an unnameable user
    /// renders as.</summary>
    private static UserRefDto? UserRef(Guid? id, ProjectCatalogueNames names) =>
        id is { } v ? new UserRefDto(v, names.NameFor(v)) : null;

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);
    private static CatalogueItemResponse? ItemOrNull(CatalogueRefDto? r) => r is null ? null : Item(r);

    private static CampaignRefResponse Item(CampaignRefDto r) => new(r.Id, r.Name);

    private static PartnerRefResponse Item(PartnerRefDto r) => new(r.Id, r.Name);

    private static UserRefResponse? Item(UserRefDto? r) => r is null ? null : new(r.Id, r.Name);
}
