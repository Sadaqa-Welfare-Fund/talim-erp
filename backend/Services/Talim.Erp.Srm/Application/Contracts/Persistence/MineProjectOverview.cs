namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// The current user's project dashboard, computed database-side in one call: the scalars plus the next projects
/// to reach their end date. Scoped to one manager. Mirrors <see cref="MineTaskOverview"/>'s shape.
/// </summary>
public sealed record MineProjectOverview(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MineProjectDueSoonRow> DueSoon);

/// <summary>One project nearing its end date. <c>Status</c> is the SmartEnum name, resolved in memory over the
/// truncated list.</summary>
public sealed record MineProjectDueSoonRow(
    Guid Id,
    string Title,
    DateTimeOffset EndDate,
    string Status);
