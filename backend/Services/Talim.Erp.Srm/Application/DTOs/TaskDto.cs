namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A task as a response carries it. The task type and the tags travel as { id, name }, and so does the
/// one owner reference that is set — all cross-aggregate, all named for the same reason: an id alone cannot be
/// displayed. Status and priority carry their SmartEnum { id, name }. The assignee stays a bare id: it names a
/// user in the Identity service, not a row this module can look up. <c>IsOverdue</c> is derived at read time
/// and has no column.
/// <para>
/// The two axes are reported side by side and neither is derived from the other: a task can be
/// <c>InProgress</c> and blocked at the same time, and a client that wants one chip merges them itself.
/// </para></summary>
public sealed record TaskDto(
    Guid Id,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    CatalogueRefDto TaskType,
    CatalogueRefDto Priority,
    CatalogueRefDto Status,
    UserRefDto Assignee,
    bool IsOverdue,
    bool IsBlocked,
    string? BlockReason,
    UserRefDto? BlockedBy,
    DateTimeOffset? BlockedOnUtc,
    DateTimeOffset? CompletedOnUtc,
    string? CancellationReason,
    UserRefDto? CancelledBy,
    DateTimeOffset? CancelledOnUtc,
    PartnerRefDto? Partner,
    CampaignRefDto? Campaign,
    ProjectRefDto? Project,
    ContactRefDto? Contact,
    IReadOnlyCollection<CatalogueRefDto> Tags,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
