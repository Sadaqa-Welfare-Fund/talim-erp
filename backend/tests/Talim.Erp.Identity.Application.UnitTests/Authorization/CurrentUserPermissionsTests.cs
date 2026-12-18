using System.Security.Claims;
using Talim.Erp.Identity.Application.Contracts.Authorization;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class CurrentUserPermissionsTests
{
    private const string Sub = "kc-sub-1";

    private static User SampleUser(bool active = true)
    {
        var user = User.Create(ExternalUserId.From(Sub), "jdoe", "jdoe@x.com", "John", "Doe", DateTimeOffset.UtcNow);
        if (!active)
        {
            user.Deactivate();
        }
        return user;
    }

    private static (CurrentUserPermissions sut, Mock<IPermissionMapCache> cache) Build(
        string? subject,
        User? user,
        string[] roleKeys,
        PermissionMap map,
        Claim[]? extraClaims = null)
    {
        var cache = new Mock<IPermissionMapCache>();
        cache.Setup(c => c.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(map);

        var claims = new List<Claim>();
        if (subject is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, subject));
        }
        if (extraClaims is not null)
        {
            claims.AddRange(extraClaims);
        }

        var identity = new ClaimsIdentity(claims, subject is null ? null : "test");
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(new DefaultHttpContext { User = new ClaimsPrincipal(identity) });

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByExternalIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var userRoles = new Mock<IUserRoleRepository>();
        userRoles.Setup(r => r.ListRoleKeysByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roleKeys);

        return (new CurrentUserPermissions(cache.Object, accessor.Object, userRepo.Object, userRoles.Object), cache);
    }

    private static PermissionMap MapWith(params (string role, string[] perms)[] entries)
        => new(1, entries.ToDictionary(
            e => e.role,
            e => (IReadOnlySet<string>)e.perms.ToHashSet(StringComparer.Ordinal),
            StringComparer.OrdinalIgnoreCase));

    [Fact]
    public async Task Grants_permission_from_assigned_role()
    {
        var (sut, _) = Build(Sub, SampleUser(), ["platform-admin"], MapWith(("platform-admin", ["authz.read"])));
        Assert.True(await sut.HasPermissionAsync("authz.read"));
    }

    [Fact]
    public async Task Unions_permissions_across_multiple_roles()
    {
        var (sut, _) = Build(Sub, SampleUser(), ["role-a", "role-b"],
            MapWith(("role-a", ["p.one"]), ("role-b", ["p.two"])));
        Assert.True(await sut.HasPermissionAsync("p.one"));
        Assert.True(await sut.HasPermissionAsync("p.two"));
    }

    [Fact]
    public async Task Mirrored_user_with_no_roles_gets_empty()
    {
        var (sut, _) = Build(Sub, SampleUser(), [], MapWith(("platform-admin", ["authz.read"])));
        Assert.Empty(await sut.GetPermissionsAsync());
    }

    [Fact]
    public async Task Unmirrored_subject_gets_empty()
    {
        var (sut, _) = Build(Sub, user: null, ["platform-admin"], MapWith(("platform-admin", ["authz.read"])));
        Assert.Empty(await sut.GetPermissionsAsync());
    }

    [Fact]
    public async Task Inactive_user_gets_empty()
    {
        var (sut, _) = Build(Sub, SampleUser(active: false), ["platform-admin"],
            MapWith(("platform-admin", ["authz.read"])));
        Assert.Empty(await sut.GetPermissionsAsync());
    }

    [Fact]
    public async Task No_subject_gets_empty()
    {
        var (sut, _) = Build(subject: null, SampleUser(), ["platform-admin"], MapWith(("platform-admin", ["authz.read"])));
        Assert.Empty(await sut.GetPermissionsAsync());
    }

    [Fact]
    public async Task Ignores_jwt_role_claims_uses_user_role()
    {
        var (sut, _) = Build(
            Sub, SampleUser(),
            roleKeys: ["db-role"],
            map: MapWith(("db-role", ["p.db"]), ("jwt-role", ["q.jwt"])),
            extraClaims: [new Claim(ClaimTypes.Role, "jwt-role")]);

        Assert.True(await sut.HasPermissionAsync("p.db"));   // from UserRole
        Assert.False(await sut.HasPermissionAsync("q.jwt")); // JWT role ignored
    }

    [Fact]
    public async Task Resolves_once_and_memoizes()
    {
        var (sut, cache) = Build(Sub, SampleUser(), ["platform-admin"], MapWith(("platform-admin", ["authz.read"])));

        await sut.HasPermissionAsync("authz.read");
        await sut.HasPermissionAsync("authz.read");

        cache.Verify(c => c.GetAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
