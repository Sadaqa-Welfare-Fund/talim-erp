namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// A project as the API returns it. Every reference carries `{ id, name }` so a client renders the response
/// without holding a second collection: for the catalogues (type, country, currency) the id is the row Guid, for
/// the SmartEnums (priority, status) it is the code a write sends back, and for the campaign and the partner it
/// is the Guid their own writes accept. <c>ManagerUserId</c> stays a bare id — it names a user in the Identity
/// service, not a row this module resolves.
/// </summary>
public sealed record ProjectResponse(
    Guid Id,
    string Code,
    int Year,
    string Title,
    string? Description,
    CatalogueItemResponse? City,
    CatalogueItemResponse ProjectType,
    CampaignRefResponse Campaign,
    PartnerRefResponse Partner,
    CatalogueItemResponse Country,
    CatalogueItemResponse Currency,
    decimal ExchangeRateToBase,
    DateTimeOffset StartDate,
    DateTimeOffset? EndDate,
    bool IsOngoing,
    CatalogueItemResponse Priority,
    CatalogueItemResponse Status,
    bool IsPaused,
    bool IsDelayed,
    string? PauseReason,
    UserRefResponse? PausedBy,
    DateTimeOffset? PausedOnUtc,
    UserRefResponse? Manager,
    int? TargetQty,
    int? BeneficiaryCount,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueItemResponse> Tags);

/// <summary>A project as a list row shows it. The campaign and the partner are named here on the same terms as
/// the full read — both are scalar columns on the project, so naming them leaves the list's ordering, filtering
/// and total count untouched.</summary>
public sealed record ProjectListItemResponse(
    Guid Id,
    string Code,
    int Year,
    string Title,
    CatalogueItemResponse ProjectType,
    CampaignRefResponse Campaign,
    PartnerRefResponse Partner,
    UserRefResponse? Manager,
    CatalogueItemResponse Country,
    CatalogueItemResponse Priority,
    CatalogueItemResponse Status,
    bool IsPaused,
    bool IsDelayed,
    DateTimeOffset StartDate,
    DateTimeOffset? EndDate,
    bool IsOngoing,
    DateTimeOffset CreatedOnUtc);

/// <summary>One row of a project's activity timeline.
/// <para>
/// <c>Actor</c> is who did the thing, named from the audit stamp; <c>CreatedBy</c> is that same stamp, raw —
/// who wrote the row. Both are kept, the way <c>NoteResponse</c> keeps <c>Author</c> beside its stamp: the two
/// questions are distinct even where the answer is the same user. <c>Actor</c> is <c>null</c> when the row has
/// no attributable writer.
/// </para>
/// <para>
/// <c>Description</c> carries the action and, for a rejection, the reason — and no user id. Rows written
/// before that rule took effect are the exception: they lead with the actor's id in their text, and are not
/// rewritten, the log being append-only. Render <c>Actor</c>.
/// </para></summary>
public sealed record ProjectActivityLogResponse(
    Guid Id, string Action, string Description, DateTimeOffset OccurredOnUtc, UserRefResponse? Actor,
    string? CreatedBy);

/// <summary>A project's lifecycle: its status transitions, oldest first, and the full rejection and cancellation
/// reasons. <c>Status</c> on each entry is a <c>ProjectStatus</c> code, or <c>Created</c> for Draft.</summary>
public sealed record ProjectLifecycleResponse(
    IReadOnlyList<ProjectLifecycleEntryResponse> Entries, string? RejectionReason, string? CancellationReason);

public sealed record ProjectLifecycleEntryResponse(string Status, DateTimeOffset OccurredOnUtc, UserRefResponse? Actor);
