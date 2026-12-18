namespace Talim.Erp.SharedKernel.Identity;

/// <summary>
/// Cross-module seam for checking a user reference before another module persists it. A module holding a
/// <c>Guid</c> that names a user — a project's or campaign's manager, say — cannot carry a foreign key to
/// Identity's table, so this is how it verifies the reference points at somebody real before accepting it.
/// <para>
/// Deliberately separate from <see cref="IUserExternalIdResolver"/> in this same folder: that seam translates
/// between the canonical local UUID and the external IdP subject, which is a different question. Widening it
/// would leave it with a name that no longer describes what it does.
/// </para>
/// </summary>
public interface IUserDirectory
{
    /// <summary>
    /// Whether the local user UUID names a user that is mirrored locally AND active. Named for the check rather
    /// than the lookup on purpose — an <c>ExistsAsync</c> reads as satisfied by a deactivated user, and a caller
    /// validating a reference it is about to store almost never wants that.
    /// </summary>
    Task<bool> IsActiveUserAsync(Guid localUserId, CancellationToken cancellationToken = default);
}
