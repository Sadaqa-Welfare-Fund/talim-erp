namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>One append-only row of a task's activity log.
/// <para>
/// <c>Actor</c> is who did the thing, named from the audit stamp; <c>CreatedBy</c> is that same stamp, raw —
/// who wrote the row. Both are kept, the way <c>NoteResponse</c> keeps <c>Author</c> beside its stamp: the two
/// questions are distinct even where the answer is the same user. <c>Actor</c> is <c>null</c> when the row has
/// no attributable writer.
/// </para>
/// <para>
/// <c>Description</c> carries the action and, for a cancellation or a block, the reason — and no user id.
/// Rows written before that rule took effect are the exception: they lead with the actor's id in their text,
/// and are not rewritten, the log being append-only. Render <c>Actor</c>.
/// </para></summary>
public sealed record TaskActivityLogResponse(
    Guid Id, string Action, string Description, DateTimeOffset OccurredOnUtc, UserRefResponse? Actor,
    string? CreatedBy);
