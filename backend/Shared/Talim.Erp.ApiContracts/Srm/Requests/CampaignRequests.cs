namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// Body for <c>POST /api/campaigns</c>. Name, type, start and end are required; description, manager and an
/// initial status are optional. The initial status is restricted to <c>Draft</c> or <c>Active</c> and defaults
/// to Draft.
/// </summary>
public sealed record CreateCampaignRequest(
    string Name,
    Guid? CampaignTypeId = null,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    string? Status = null,
    IReadOnlyList<Guid>? TagIds = null);

/// <summary>
/// Body for <c>PUT /api/campaigns/{id}</c> — a full replace: the supplied values become the campaign's complete
/// state, and an omitted optional value clears it. Status is absent by design; lifecycle moves through
/// <c>PUT /api/campaigns/{id}/status</c>.
/// <para>
/// <c>TagIds</c> replaces the tags too — omitted clears them. At most 50; a retired tag the campaign already
/// carries may be kept, never newly added.
/// </para>
/// </summary>
public sealed record UpdateCampaignRequest(
    string Name,
    Guid? CampaignTypeId = null,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    IReadOnlyList<Guid>? TagIds = null);

/// <summary>Body for <c>PUT /api/campaigns/{id}/status</c> — the target CampaignStatus name.</summary>
public sealed record ChangeCampaignStatusRequest(string Status);
