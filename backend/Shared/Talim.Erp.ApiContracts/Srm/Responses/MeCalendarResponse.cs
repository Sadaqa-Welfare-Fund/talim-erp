namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The current user's calendar for a window: what is theirs and pinned to a date inside <c>[from, to)</c>.
/// <c>from</c>/<c>to</c> echo the request, normalized to UTC. The server does not decide what a "day" is — the
/// client buckets <c>items</c> by its own local day. Ordered by <c>date</c>, then <c>kind</c>, then <c>id</c>.
/// Modules the caller cannot read contribute no items.
/// </summary>
public sealed record MeCalendarResponse(
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<MeCalendarItemResponse> Items);

/// <summary>
/// One pinned item. <c>kind</c> is <c>task</c>, <c>project</c> or <c>campaign</c> (title = a campaign's name);
/// <c>dateKind</c> is <c>due</c> (a task's due date) or <c>end</c> (a project's or campaign's end date).
/// <c>status</c> is the SmartEnum name. <c>isOverdue</c> is the domain's own rule (task overdue, project or
/// campaign delayed). <c>priority</c> and <c>isBlocked</c> are task-only and <c>isPaused</c> project-only: null on
/// every other kind, present on the wire as null.
/// </summary>
public sealed record MeCalendarItemResponse(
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
