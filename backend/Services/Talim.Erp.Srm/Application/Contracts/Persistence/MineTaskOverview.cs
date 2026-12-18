namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// The current user's task dashboard, computed database-side in one call — the scalars plus the top few tasks
/// about to come due. Mirrors the shape of <see cref="TaskStatisticCounts"/> (scalars + a list) but scoped to
/// one assignee. <c>DueSoonCount</c> is the full count of due-soon tasks; <c>DueSoon</c> is the truncated list,
/// so the badge stays honest when there are more than the list shows. Likewise, <c>Overdue</c> is the full
/// overdue count and <c>OverdueItems</c> is the truncated, oldest-first list of overdue rows.
/// </summary>
public sealed record MineTaskOverview(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MineTaskDueSoonRow> DueSoon,
    IReadOnlyList<MineTaskDueSoonRow> OverdueItems);

/// <summary>One about-to-come-due task. <c>Priority</c> and <c>Status</c> are the SmartEnum names, resolved in
/// memory over the truncated list rather than translated in SQL.</summary>
public sealed record MineTaskDueSoonRow(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    string Priority,
    string Status);
