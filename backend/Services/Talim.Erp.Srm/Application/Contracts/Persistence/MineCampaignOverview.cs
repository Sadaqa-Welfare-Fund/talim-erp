namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// The current user's campaign dashboard, computed database-side in one call: the scalars plus the next campaigns
/// to reach their end date. Scoped to one manager. Mirrors <see cref="MineProjectOverview"/>'s shape; "delayed" is
/// <c>Campaign.DelayedAsOf</c>, the same rule <c>Campaign.IsDelayed</c> evaluates.
/// </summary>
public sealed record MineCampaignOverview(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MineCampaignDueSoonRow> DueSoon);

/// <summary>One campaign nearing its end date. <c>Status</c> is the SmartEnum name, resolved in memory over the
/// truncated list.</summary>
public sealed record MineCampaignDueSoonRow(
    Guid Id,
    string Name,
    DateTimeOffset EndDate,
    string Status);
