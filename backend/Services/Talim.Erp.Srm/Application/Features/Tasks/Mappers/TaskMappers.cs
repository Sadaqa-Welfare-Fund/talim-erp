using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Tasks.Mappers;

internal static class TaskMappers
{
    private static CatalogueRefDto Ref(ICatalogue c) => new(c.Id, c.DisplayName);
    private static CatalogueRefDto Cat(Guid id, TaskCatalogueNames names) => new(id.ToString(), names.NameFor(id));

    public static TaskDto ToDto(TaskItem t, TaskCatalogueNames names, DateTimeOffset nowUtc) => new(
        t.Id, t.Title, t.Description, t.DueAt,
        Cat(t.TaskTypeId, names), Ref(t.Priority), Ref(t.Status),
        UserRef(t.AssigneeUserId, names), t.IsOverdue(nowUtc),
        t.IsBlocked, t.BlockReason, UserRef(t.BlockedByUserId, names), t.BlockedOnUtc,
        t.CompletedOnUtc, t.CancellationReason, UserRef(t.CancelledByUserId, names), t.CancelledOnUtc,
        PartnerRef(t.PartnerId, names), CampaignRef(t.CampaignId, names),
        ProjectRef(t.ProjectId, names), ContactRef(t.ContactId, names),
        TagRefs(t, names),
        t.CreatedOnUtc, t.CreatedBy, t.LastModifiedOnUtc, t.LastModifiedBy);

    public static TaskListItemDto ToListItemDto(TaskItem t, TaskCatalogueNames names, DateTimeOffset nowUtc) => new(
        t.Id, t.Title, t.Description, t.DueAt,
        Cat(t.TaskTypeId, names), Ref(t.Priority), Ref(t.Status),
        UserRef(t.AssigneeUserId, names), t.IsOverdue(nowUtc), t.IsBlocked,
        PartnerRef(t.PartnerId, names), CampaignRef(t.CampaignId, names),
        ProjectRef(t.ProjectId, names), ContactRef(t.ContactId, names),
        TagRefs(t, names),
        t.CreatedOnUtc);

    public static TaskResponse ToResponse(TaskDto d) => new(
        d.Id, d.Title, d.Description, d.DueAt,
        Item(d.TaskType), Item(d.Priority), Item(d.Status),
        Item(d.Assignee), d.IsOverdue,
        d.IsBlocked, d.BlockReason, ItemOrNull(d.BlockedBy), d.BlockedOnUtc,
        d.CompletedOnUtc, d.CancellationReason, ItemOrNull(d.CancelledBy), d.CancelledOnUtc,
        Item(d.Partner), Item(d.Campaign), Item(d.Project), Item(d.Contact),
        d.Tags.Select(Item).ToList(),
        d.CreatedOnUtc, d.CreatedBy, d.LastModifiedOnUtc, d.LastModifiedBy);

    public static TaskListItemResponse ToListItemResponse(TaskListItemDto d) => new(
        d.Id, d.Title, d.Description, d.DueAt,
        Item(d.TaskType), Item(d.Priority), Item(d.Status),
        Item(d.Assignee), d.IsOverdue, d.IsBlocked,
        Item(d.Partner), Item(d.Campaign), Item(d.Project), Item(d.Contact),
        d.Tags.Select(Item).ToList(),
        d.CreatedOnUtc);

    /// <summary>The tags, named from the same map as everything else — the resolver folded them in, so this
    /// reaches for nothing. Order follows the link rows; a task's tags are a set, not a sequence.</summary>
    private static IReadOnlyCollection<CatalogueRefDto> TagRefs(TaskItem t, TaskCatalogueNames names) =>
        t.TagIds.Select(id => Cat(id, names)).ToList();

    // The four owner references are nullable in the schema but mutually exclusive and mandatory in the domain:
    // exactly one is ever non-null, so exactly one of these returns a reference and the other three return null.
    private static PartnerRefDto? PartnerRef(Guid? id, TaskCatalogueNames names) =>
        id is { } v ? new PartnerRefDto(v, names.NameFor(v)) : null;

    private static CampaignRefDto? CampaignRef(Guid? id, TaskCatalogueNames names) =>
        id is { } v ? new CampaignRefDto(v, names.NameFor(v)) : null;

    private static ProjectRefDto? ProjectRef(Guid? id, TaskCatalogueNames names) =>
        id is { } v ? new ProjectRefDto(v, names.NameFor(v)) : null;

    private static ContactRefDto? ContactRef(Guid? id, TaskCatalogueNames names) =>
        id is { } v ? new ContactRefDto(v, names.NameFor(v)) : null;

    public static TaskStatisticsResponse ToStatisticsResponse(TaskStatisticsDto d) => new(
        d.GeneratedAt,
        d.Total,
        d.Blocked,
        d.Overdue,
        Buckets(d.ByStatus),
        Buckets(d.ByPriority),
        Buckets(d.ByType),
        Buckets(d.ByOwnerKind),
        Buckets(d.WithTag));

    /// <summary>Order is carried through as given: the handler decided it — member order for a closed axis,
    /// count descending for an open one — and re-sorting here would silently override that.</summary>
    private static IReadOnlyList<StatisticCountResponse> Buckets(IReadOnlyList<StatisticCountDto> buckets) =>
        [.. buckets.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))];

    /// <summary>The assignee, always present. <c>NameFor</c> falls back to the id when the mirror has no row, so
    /// this never has to decide what an unnameable user renders as.</summary>
    private static UserRefDto UserRef(Guid id, TaskCatalogueNames names) => new(id, names.NameFor(id));

    /// <summary>A transition actor — absent until the transition happens.</summary>
    private static UserRefDto? UserRef(Guid? id, TaskCatalogueNames names) =>
        id is { } v ? new UserRefDto(v, names.NameFor(v)) : null;

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);

    private static PartnerRefResponse? Item(PartnerRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static CampaignRefResponse? Item(CampaignRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static ProjectRefResponse? Item(ProjectRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static ContactRefResponse? Item(ContactRefDto? r) => r is null ? null : new(r.Id, r.Name);

    /// <summary>The assignee, always present.</summary>
    private static UserRefResponse Item(UserRefDto r) => new(r.Id, r.Name);

    /// <summary>A transition actor. Named apart from the overload above rather than overloaded on nullability:
    /// a nullable reference type is an annotation, not a distinct type, so the two would be the same signature.</summary>
    private static UserRefResponse? ItemOrNull(UserRefDto? r) => r is null ? null : new(r.Id, r.Name);
}
