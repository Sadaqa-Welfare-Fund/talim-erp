using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Resolves the actor behind a page of activity rows, so an activity response can carry `{ id, name }` without
/// its aggregate ever knowing what an Identity user is.
/// <para>
/// Shared by all five activity logs rather than declared per feature slice, unlike the module's other name
/// resolvers. Those exist per slice because each resolves four to six different kinds of reference —
/// <c>NoteReferenceNameResolver</c> takes six repositories, and what it resolves is particular to a note. This
/// resolves one kind, from one seam, out of one input type, for five callers whose rows are identical in
/// shape. Five copies would be five places to keep the same parse rule.
/// </para>
/// </summary>
public interface IActivityActorNameResolver
{
    /// <summary>
    /// The actors behind a page of activity rows, keyed by the audit stamp they were resolved from.
    /// <para>
    /// Takes the stamps rather than the rows: the five log aggregates share no base type that exposes
    /// <c>CreatedBy</c>, and a resolver that needed one would be asking the domain to grow a type for the
    /// read side's convenience.
    /// </para>
    /// <para>
    /// One lookup for the whole page, never one per row — the stamps collapse to the handful of distinct users
    /// who wrote them. A page whose rows carry no resolvable stamp issues no lookup at all.
    /// </para>
    /// </summary>
    Task<ActivityActorNames> ResolveForListAsync(
        IEnumerable<string?> auditStamps, CancellationToken cancellationToken);
}

/// <summary>
/// The actors a page of activity rows resolved to: looked up once by the handler, handed to the projection.
/// Exists so mapping a row stays pure — it is given the actors, it never reaches for the seam.
/// </summary>
/// <remarks>
/// Never filtered by active state. A row written by somebody who has since been deactivated still reads back
/// with that person's name; blanking it would rewrite history every time an account is closed.
/// </remarks>
public sealed class ActivityActorNames
{
    private readonly Dictionary<Guid, string> _names;

    private ActivityActorNames(Dictionary<Guid, string> names) => _names = names;

    public static ActivityActorNames Empty { get; } = new([]);

    internal static ActivityActorNames From(IReadOnlyDictionary<Guid, string> names) =>
        new(new Dictionary<Guid, string>(names));

    /// <summary>
    /// The actor behind an audit stamp, or <c>null</c> when the row has no attributable writer.
    ///
    /// <para>Three inputs, three answers:</para>
    /// <list type="bullet">
    ///   <item>
    ///     <b>Absent or unparseable stamp</b> → <c>null</c>. Absent is ordinary: a row written with no user
    ///     context carries no stamp, and the reference is absent rather than an object with an empty id.
    ///     Unparseable is an anomaly the resolver has already logged — the value is not passed through as a
    ///     name, because a stamp holds a local user UUID by contract and guessing at other formats is what
    ///     <c>InAppNotificationChannel</c> removed from this codebase for being unreliable.
    ///   </item>
    ///   <item>
    ///     <b>Parseable, mirrored</b> → the id and that user's display name.
    ///   </item>
    ///   <item>
    ///     <b>Parseable, not mirrored</b> → the id, with the id as its name. `srm-user-references` requires
    ///     exactly this degradation: the stamp carries no foreign key and this module has no users table, so a
    ///     user the local mirror has not seen renders visibly wrong rather than as a 500.
    ///   </item>
    /// </list>
    /// </summary>
    public UserRefDto? ActorFor(string? auditStamp) =>
        Guid.TryParse(auditStamp, out var id)
            ? new UserRefDto(id, _names.TryGetValue(id, out var name) ? name : id.ToString())
            : null;
}
