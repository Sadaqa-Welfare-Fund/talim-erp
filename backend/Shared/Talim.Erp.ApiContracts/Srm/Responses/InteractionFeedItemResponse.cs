namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// One recorded act in the system-wide feed.
/// <para>
/// <c>entityType</c> carries the module's canonical name — the same vocabulary <c>?modules=</c> on the overview
/// and <c>?types=</c> on the catalogue directory use — and with <c>entityId</c> is enough to link to the record.
/// </para>
/// <para>
/// <c>entityName</c> is the entity's name as it stands now and is <c>null</c> when it could not be resolved; the
/// item still carries its type and id, because losing the record of an act because its subject cannot be named
/// would be an audit trail lying by omission. <c>description</c> is the opposite kind of value: the text
/// recorded at the time, unaltered.
/// </para>
/// <para>
/// <c>actor</c> is absent for a row written with no user context — a background job, or a caller the local user
/// mirror had not yet seen.
/// </para></summary>
public sealed record InteractionFeedItemResponse(
    Guid Id,
    string EntityType,
    Guid EntityId,
    string? EntityName,
    string Action,
    string Description,
    DateTimeOffset OccurredOnUtc,
    UserRefResponse? Actor);
