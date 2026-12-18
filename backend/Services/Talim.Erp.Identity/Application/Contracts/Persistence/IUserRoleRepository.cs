using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Identity.Application.Contracts.Persistence;

public interface IUserRoleRepository : IRepository<UserRole>, IReadRepository<UserRole>
{
    Task<IReadOnlyList<UserRole>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserRole?> GetAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default);

    /// <summary>The distinct keys of the roles assigned to the user, for permission resolution (ADR-0009 C2).</summary>
    Task<IReadOnlyList<string>> ListRoleKeysByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>True when any user currently holds the role — guards role deletion (revoke-first).</summary>
    Task<bool> AnyByRoleIdAsync(Guid roleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// True when <paramref name="userId"/> is an active user holding <paramref name="permissionKey"/> through any of
    /// their roles and no <em>other</em> active user holds it — i.e. removing their access would leave nobody able
    /// to exercise the permission. With <paramref name="afterRevokingRoleId"/>, true only when that role is the
    /// user's sole path to the permission (revoking it would remove the last holder). Read from the store, not from
    /// the cached permission map.
    /// </summary>
    Task<bool> IsLastActiveHolderAsync(
        Guid userId, string permissionKey, Guid? afterRevokingRoleId = null, CancellationToken cancellationToken = default);

    /// <summary>Role keys per user for a set of users, resolved in one query (no N+1) — for the user list.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ListRoleKeysByUserIdsAsync(
        IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);
}
