namespace Talim.Erp.SharedKernel.Identity;

/// <summary>
/// Cross-module seam for naming users a module references but cannot look up. A module holding a <c>Guid</c>
/// that names a user — a task's assignee, a project's manager, whoever paused something — cannot read
/// Identity's tables, so this is how it turns those ids into something a response can display.
/// <para>
/// Deliberately a sibling of <see cref="IUserDirectory"/> rather than a widening of it. That seam answers one
/// question — is this reference somebody real and active — and its own documentation refuses to grow past it,
/// because a name that no longer describes what a type does is worse than a second type. Displaying and
/// validating are different questions, so they are different interfaces.
/// </para>
/// </summary>
public interface IUserDisplayNameDirectory
{
    /// <summary>
    /// The display names for the supplied local user ids, keyed by id. Ids that match no user are simply absent
    /// from the map — a caller decides what a missing name means, and for a read that is usually a fallback
    /// rather than a failure.
    /// <para>
    /// Takes a set rather than a single id, and that is the point of the seam: a list resolves a whole page in
    /// one lookup instead of one per row. A single-id method already exists inside Identity for callers that
    /// genuinely have one id; reaching for it from a page is the N+1 this signature exists to prevent.
    /// </para>
    /// <para>
    /// Does <strong>not</strong> filter by active state. A record referencing somebody who has since been
    /// deactivated must still read back with that person's name — blanking it would rewrite history every time
    /// an account is closed.
    /// </para>
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(
        IEnumerable<Guid> localUserIds, CancellationToken cancellationToken = default);
}
