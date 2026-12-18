namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>The current user's calendar for <c>[From, To)</c>, both in UTC, its items already merged and
/// ordered by date, kind, id.</summary>
public sealed record MeCalendarDto(
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<MeCalendarItemDto> Items);

/// <summary>One calendar item. <c>Priority</c>/<c>IsBlocked</c> are task-only, <c>IsPaused</c> project-only.</summary>
public sealed record MeCalendarItemDto(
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
