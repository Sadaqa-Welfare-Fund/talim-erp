namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>POST /api/projects</c>. Code and status are server-controlled (not accepted).</summary>
public sealed record CreateProjectRequest(
    string Title,
    Guid? ProjectTypeId = null,
    Guid? CampaignId = null,
    Guid? PartnerId = null,
    Guid? CountryId = null,
    int Year = 0,
    bool IsOngoing = false,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    string? Priority = null,
    Guid? CurrencyId = null,
    decimal ExchangeRateToBase = 0m,
    Guid? CityId = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    int? TargetQty = null,
    int? BeneficiaryCount = null,
    IReadOnlyList<Guid>? TagIds = null);

/// <summary>Body for <c>PUT /api/projects/{id}/status</c> — names the target status; the handler routes it to the
/// matching guarded transition. Reason is required only when the target is Rejected (optional for Cancelled).</summary>
public sealed record ChangeProjectStatusRequest(string Status, string? Reason = null);

/// <summary>Body for <c>POST /api/projects/{id}/pause</c> — flips the pause flag. <c>IsPaused = true</c> pauses
/// with an optional reason; <c>false</c> resumes (reason ignored).</summary>
public sealed record PauseProjectRequest(bool IsPaused, string? Reason = null);
