namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A project's lifecycle: its status transitions, oldest first, and the reasons behind a rejection or a
/// cancellation. The reasons come from the project, not the log — a log description is cut at 500 characters
/// and a reason may run to 1000.
/// </summary>
public sealed record ProjectLifecycleDto(
    IReadOnlyList<ProjectLifecycleEntryDto> Entries, string? RejectionReason, string? CancellationReason);

/// <summary>One status transition. <c>Status</c> is the log action: a <c>ProjectStatus</c> code, or
/// <c>Created</c> for Draft. <c>Actor</c> is absent when the row has no attributable writer.</summary>
public sealed record ProjectLifecycleEntryDto(string Status, DateTimeOffset OccurredOnUtc, UserRefDto? Actor);
