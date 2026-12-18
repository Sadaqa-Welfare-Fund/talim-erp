namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a task as a list row — the full read minus the block and cancellation paperwork,
/// which a row does not show. The blocked flag stays: the row has to say the work is stuck. The description is
/// carried in full and untruncated; a client that wants a one-line preview clips it itself.</summary>
public sealed record TaskListItemResponse(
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
    PartnerRefResponse? Partner,
    CampaignRefResponse? Campaign,
    ProjectRefResponse? Project,
    ContactRefResponse? Contact,
    IReadOnlyCollection<CatalogueItemResponse> Tags,
    DateTimeOffset CreatedOnUtc);
