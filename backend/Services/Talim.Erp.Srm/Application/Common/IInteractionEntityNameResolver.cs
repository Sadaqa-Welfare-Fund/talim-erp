namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Names the entities a page of interaction rows is about, so a feed item can say "Partner ACME" rather than a
/// bare id.
/// <para>
/// The sibling of <see cref="IActivityActorNameResolver"/>, which does the same job for the <em>actor</em>. An
/// activity row identifies two things — who acted and what they acted on — and per-parent timelines only ever
/// needed the first, because the second is the screen the reader is already on. A system-wide feed has no such
/// context and needs both.
/// </para>
/// <para>
/// <strong>Resolved on read, not stored on the row.</strong> An item therefore shows the entity's <em>current</em>
/// name. Deliberate, and worth contrasting with the opposite call made for an assessment rating, where the
/// criterion's name is snapshotted onto the log row: there the name <em>is</em> the judgement being recorded, so
/// a later rename must not rewrite it. Here the name is a pointer — the reader wants to reach the record as it
/// stands, and a renamed partner is the same partner. Snapshotting would also mean a column on five tables and a
/// backfill, to arrive at a worse answer.
/// </para>
/// <para>
/// One lookup per entity type present on the page, never one per row, and none at all for a type the page did
/// not return.
/// </para>
/// </summary>
public interface IInteractionEntityNameResolver
{
    /// <summary>The names for the referenced entities, batched by type.</summary>
    Task<InteractionEntityNames> ResolveAsync(
        IEnumerable<InteractionEntityReference> references, CancellationToken cancellationToken);
}

/// <summary>An entity a feed item is about: which module owns it, and which row.</summary>
public readonly record struct InteractionEntityReference(SrmModule EntityType, Guid EntityId);

/// <summary>
/// The names a page of interaction rows resolved to: looked up once by the handler, handed to the projection.
/// Exists so mapping a row stays pure — it is given the names, it never reaches for a repository.
/// </summary>
public sealed class InteractionEntityNames
{
    private readonly Dictionary<InteractionEntityReference, string> _names;

    private InteractionEntityNames(Dictionary<InteractionEntityReference, string> names) => _names = names;

    public static InteractionEntityNames Empty { get; } = new([]);

    internal static InteractionEntityNames From(IDictionary<InteractionEntityReference, string> names) =>
        new(new Dictionary<InteractionEntityReference, string>(names));

    /// <summary>
    /// The entity's name, or <c>null</c> when it could not be resolved.
    /// <para>
    /// An unresolvable name costs the item its name and nothing else — it keeps its type, its id, its action and
    /// its description, and stays in the feed. Dropping the row would be an audit trail lying by omission: the
    /// act happened, and its record must not disappear because its subject cannot currently be named.
    /// <c>ActivityActorNames</c> takes the same position on a stamp it cannot resolve.
    /// </para>
    /// </summary>
    public string? NameFor(SrmModule entityType, Guid entityId) =>
        _names.TryGetValue(new InteractionEntityReference(entityType, entityId), out var name) ? name : null;
}
