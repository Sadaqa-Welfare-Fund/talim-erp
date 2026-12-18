namespace Talim.Erp.SharedKernel.Identity;

/// <summary>
/// Cross-module seam for reaching a user by email. A module holding a <c>Guid</c> that names a user cannot
/// read Identity's tables, so this is how it turns that id into a deliverable address — the Notifications
/// module resolves an email-channel recipient here at queue time, so publishers never have to know anybody's
/// address.
/// <para>
/// Deliberately a sibling of <see cref="IUserDirectory"/> and <see cref="IUserDisplayNameDirectory"/> rather
/// than a widening of either: validating a reference, displaying a name and reaching somebody are different
/// questions, and a name that no longer describes what a type does is worse than a second type.
/// </para>
/// </summary>
public interface IUserEmailDirectory
{
    /// <summary>
    /// The email address on record for the supplied local user id, or <c>null</c> when there is no data — the
    /// id names no user, or the user's mirrored email is empty (the column is nullable; the mirror is synced
    /// from the identity provider). Null means "no address", never "something broke": infrastructure faults
    /// propagate as exceptions so the caller can classify them as transient instead of silently skipping.
    /// <para>
    /// Single-id on purpose — queue-time resolution genuinely has exactly one recipient. Does
    /// <strong>not</strong> filter by active state: deactivation gates those who <em>reference</em> a user
    /// (that is <see cref="IUserDirectory"/>'s question), not deliveries addressed to one.
    /// </para>
    /// </summary>
    Task<string?> GetEmailAsync(Guid localUserId, CancellationToken cancellationToken = default);
}
