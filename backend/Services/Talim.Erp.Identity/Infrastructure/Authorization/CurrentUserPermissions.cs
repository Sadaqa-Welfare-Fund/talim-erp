using System.Security.Claims;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Microsoft.AspNetCore.Http;

namespace Talim.Erp.Identity.Infrastructure.Authorization;

/// <summary>
/// Resolves a request's effective permissions from the app DB (ADR-0009 C2): the authenticated subject →
/// local <c>User</c> → the user's <c>UserRole</c> role keys → the cached role→permission map → the flat permission
/// set. It no longer reads <see cref="ClaimTypes.Role"/> from the JWT.
/// <para>
/// The local user is resolved here (from the HTTP principal + <see cref="IUserRepository"/>), NOT from
/// <c>ICurrentUserContext</c>: that is populated by CurrentUserResolutionMiddleware which runs AFTER the
/// authorization middleware, so depending on it would resolve null at authorization time and deny everyone.
/// </para>
/// Fail-closed: no subject, an unmirrored subject, an <b>inactive</b> user, or no <c>UserRole</c> → an empty set
/// (never an error). The user is read fresh once per request (memoized), so assignment and active-state changes
/// propagate without re-login and with no per-user cache to invalidate.
/// </summary>
public sealed class CurrentUserPermissions(
    IPermissionMapCache cache,
    IHttpContextAccessor httpContextAccessor,
    IUserRepository userRepository,
    IUserRoleRepository userRoleRepository)
    : ICurrentUserPermissions
{
    private readonly IPermissionMapCache _cache = cache;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private IReadOnlySet<string>? _resolved;

    public async ValueTask<bool> HasPermissionAsync(string permissionKey, CancellationToken cancellationToken = default)
        => (await GetPermissionsAsync(cancellationToken)).Contains(permissionKey);

    public async ValueTask<IReadOnlySet<string>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        // Resolved once per request, then memoized (a request is logically single-threaded, so no locking).
        if (_resolved is not null)
        {
            return _resolved;
        }

        var empty = new HashSet<string>(StringComparer.Ordinal);

        var principal = _httpContextAccessor.HttpContext?.User;
        var subject = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject))
        {
            return _resolved = empty;
        }

        // sub → local User (id + active state in one query). Null when the user has not been mirrored yet, or
        // inactive when deactivated in the IdP — both fail-closed, not an error.
        var user = await _userRepository.GetByExternalIdAsync(subject, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return _resolved = empty;
        }

        var roleKeys = await _userRoleRepository.ListRoleKeysByUserIdAsync(user.Id, cancellationToken);
        if (roleKeys.Count == 0)
        {
            return _resolved = empty;
        }

        var map = await _cache.GetAsync(cancellationToken);
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var roleKey in roleKeys)
        {
            if (map.RoleToPermissions.TryGetValue(roleKey, out var perms))
            {
                result.UnionWith(perms);
            }
        }

        return _resolved = result;
    }
}
