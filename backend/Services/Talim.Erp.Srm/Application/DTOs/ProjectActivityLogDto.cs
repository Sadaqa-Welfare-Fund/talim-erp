namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>One entry in a project's activity timeline. <c>Actor</c> is who did the thing and <c>CreatedBy</c>
/// is who wrote the row — the same user here, a log row being written by the caller whose transition raised
/// it. <c>Actor</c> is resolved from the stamp and is absent when the row has no attributable writer.</summary>
public sealed record ProjectActivityLogDto(
    Guid Id, string Action, string Description, DateTimeOffset OccurredOnUtc, UserRefDto? Actor,
    string? CreatedBy);
