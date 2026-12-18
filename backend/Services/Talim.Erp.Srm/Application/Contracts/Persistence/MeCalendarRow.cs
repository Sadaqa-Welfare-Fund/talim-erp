namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// One item on the current user's calendar, as a repository reads it: the date it pins to, its status name, and
/// whether it is overdue — evaluated in memory by the aggregate's own compiled rule (<c>TaskItem.IsOverdue</c>,
/// <c>Project.IsDelayed</c>, <c>Campaign.IsDelayed</c>), because those rules are expressions that do not splice
/// into a projection. <see cref="Priority"/> and <see cref="IsBlocked"/> are task-only; <see cref="IsPaused"/> is
/// project-only; null on every other kind.
/// </summary>
public sealed record MeCalendarRow(
    string Kind,
    Guid Id,
    string Title,
    DateTimeOffset Date,
    string DateKind,
    string Status,
    bool IsOverdue,
    string? Priority,
    bool? IsBlocked,
    bool? IsPaused);

/// <summary>The calendar item kinds, as they go on the wire.</summary>
public static class MeCalendarItemKind
{
    public const string Task = "task";
    public const string Project = "project";
    public const string Campaign = "campaign";
}

/// <summary>Which date an item is pinned by: a task's due date, or a project's or campaign's end date. Named so
/// <c>date</c> stays unambiguous if start dates are ever pinned too.</summary>
public static class MeCalendarDateKind
{
    public const string Due = "due";
    public const string End = "end";
}
