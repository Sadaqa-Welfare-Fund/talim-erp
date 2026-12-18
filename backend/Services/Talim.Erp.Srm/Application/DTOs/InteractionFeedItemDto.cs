namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// One recorded act in the system-wide feed: what happened, to what, by whom and when.
/// <para>
/// <c>EntityType</c> is the module's canonical name — the same vocabulary the overview's <c>?modules=</c> and
/// the catalogue directory's <c>?types=</c> use, so a client learns it once. With <c>EntityId</c> it is enough
/// to link straight to the record.
/// </para>
/// <para>
/// <c>EntityName</c> is the entity's name <em>now</em>, resolved when the feed was read rather than stored when
/// the act was recorded, and absent when it could not be resolved. <c>Description</c> is the opposite: the text
/// the log stored at the time, unaltered. The pair is deliberate — the name points at a record, the description
/// is history.
/// </para>
/// </summary>
public sealed record InteractionFeedItemDto(
    Guid Id,
    string EntityType,
    Guid EntityId,
    string? EntityName,
    string Action,
    string Description,
    DateTimeOffset OccurredOnUtc,
    UserRefDto? Actor);
