namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A project referenced from somewhere else — its id and its title. Declared beside its consumer, the
/// way <c>PartnerRefResponse</c> is declared beside the contact response that first needed it.</summary>
public sealed record ProjectRefResponse(Guid Id, string Name);

/// <summary>A contact referenced from somewhere else — its id and its name.</summary>
public sealed record ContactRefResponse(Guid Id, string Name);

/// <summary>Wire shape of a task. The assignee is a bare user id — it names a user in the Identity service, not
/// a row the SRM module can look up. <c>IsOverdue</c> is derived at read time from the server's clock and has
/// no column behind it.
/// <para>
/// <c>Status</c> and <c>IsBlocked</c> are two independent axes: a task can be in progress and blocked at once,
/// and a blocked task past its due date is still overdue. A client that wants a single chip merges them.
/// </para></summary>
public sealed record TaskResponse(
    Guid Id,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    CatalogueItemResponse TaskType,
    CatalogueItemResponse Priority,
    CatalogueItemResponse Status,
    UserRefResponse Assignee,
    bool IsOverdue,
    bool IsBlocked,
    string? BlockReason,
    UserRefResponse? BlockedBy,
    DateTimeOffset? BlockedOnUtc,
    DateTimeOffset? CompletedOnUtc,
    string? CancellationReason,
    UserRefResponse? CancelledBy,
    DateTimeOffset? CancelledOnUtc,
    PartnerRefResponse? Partner,
    CampaignRefResponse? Campaign,
    ProjectRefResponse? Project,
    ContactRefResponse? Contact,
    IReadOnlyCollection<CatalogueItemResponse> Tags,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
