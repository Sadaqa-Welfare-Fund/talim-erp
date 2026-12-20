namespace Talim.Erp.Identity.Application.Contracts.Services;

/// <summary>
/// Removes every role a user holds, staging one <c>Revoked</c> audit entry per role (role-key snapshot, actor,
/// time) — the same audit shape as a single revoke. Used by deactivate / reactivate / delete so an inactive or
/// deleted member never keeps or regains a permission. Writes only stage; the command's transaction commits.
/// </summary>
public interface IUserRoleRevoker
{
    Task RevokeAllAsync(Guid userId, Guid? actorUserId, DateTimeOffset nowUtc, CancellationToken cancellationToken);
}
