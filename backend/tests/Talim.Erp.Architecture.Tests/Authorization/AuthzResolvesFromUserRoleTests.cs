using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Infrastructure.Authorization;

namespace Talim.Erp.Architecture.Tests.Authorization;

/// <summary>
/// Arch-fitness (ADR-0009 C2): authorization resolves a user's roles from the DB <c>UserRole</c> assignments,
/// not from the JWT. Evidence: the permission resolver depends on <see cref="IUserRoleRepository"/> — the seam
/// that reads app-owned assignments — proving the resolution source moved off <c>ClaimTypes.Role</c>.
/// </summary>
public sealed class AuthzResolvesFromUserRoleTests
{
    [Fact]
    public void CurrentUserPermissions_depends_on_UserRole_repository()
    {
        var ctor = typeof(CurrentUserPermissions).GetConstructors().Single();
        var paramTypes = ctor.GetParameters().Select(p => p.ParameterType).ToArray();

        Assert.Contains(typeof(IUserRoleRepository), paramTypes);
    }
}
