namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/projects/{id}</c> — full-replace of the editable detail slice: title, the whole
/// period (start required + end via the isOngoing gate), priority, partner, delivery goals, and the optional
/// region/description/manager. Code, status, Year, the other code-feeding refs (campaign/country/type) and money
/// (currency/rate) are not accepted.
/// <para>
/// <c>TagIds</c> replaces the tags too — omitted clears them. At most 50; a retired tag the project already
/// carries may be kept, never newly added.
/// </para></summary>
public sealed record UpdateProjectRequest(
    string Title,
    bool IsOngoing = false,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    Guid? PartnerId = null,
    string? Priority = null,
    Guid? CityId = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    int? TargetQty = null,
    int? BeneficiaryCount = null,
    IReadOnlyList<Guid>? TagIds = null);
