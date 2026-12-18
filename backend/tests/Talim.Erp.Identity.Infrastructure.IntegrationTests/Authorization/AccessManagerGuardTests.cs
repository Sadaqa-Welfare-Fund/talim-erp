using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests.Authorization;

/// <summary>
/// <c>IUserRoleRepository.IsLastActiveHolderAsync</c>: the store-backed "never remove the last active access manager"
/// check used by deactivate / delete / revoke-role.
/// </summary>
public sealed class AccessManagerGuardTests
{
    private const string Manage = "authz.manage";

    private sealed record Seed(IdentityDbContext Ctx, Role Admin, Role Auditor, Role Viewer);

    private static async Task<Seed> SeedAsync()
    {
        var ctx = await TestIdentityDbContextFactory.CreateAsync();

        var manage = Permission.Create(Manage, null, isSystem: true);
        var read = Permission.Create("authz.read", null, isSystem: true);
        var admin = Role.Create("platform-admin", null);
        var auditor = Role.Create("access-auditor", null);
        var viewer = Role.Create("viewer", null);
        ctx.Permissions.AddRange(manage, read);
        ctx.Roles.AddRange(admin, auditor, viewer);
        ctx.RolePermissions.AddRange(
            RolePermission.Create(admin.Id, manage.Id),
            RolePermission.Create(admin.Id, read.Id),
            RolePermission.Create(auditor.Id, manage.Id),
            RolePermission.Create(viewer.Id, read.Id));
        await ctx.SaveChangesAsync();

        return new Seed(ctx, admin, auditor, viewer);
    }

    private static async Task<User> AddUserAsync(IdentityDbContext ctx, bool active = true, params Role[] roles)
    {
        var user = User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), $"u-{Guid.NewGuid():N}", null, null, null, DateTimeOffset.UtcNow);
        if (!active)
        {
            user.Deactivate();
        }

        ctx.Users.Add(user);
        foreach (var role in roles)
        {
            ctx.UserRoles.Add(UserRole.Create(user.Id, role.Id));
        }

        await ctx.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Sole_active_holder_is_last()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Admin);

        Assert.True(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage));
    }

    [Fact]
    public async Task Another_active_holder_through_any_role_means_not_last()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Admin);
        await AddUserAsync(s.Ctx, true, s.Auditor);

        Assert.False(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage));
    }

    [Fact]
    public async Task Inactive_other_holder_does_not_count()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Admin);
        await AddUserAsync(s.Ctx, false, s.Admin);

        Assert.True(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage));
    }

    [Fact]
    public async Task Non_holder_is_never_last()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Viewer);

        Assert.False(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage));
    }

    [Fact]
    public async Task Inactive_user_is_not_a_holder()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, false, s.Admin);

        Assert.False(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage));
    }

    [Fact]
    public async Task Revoking_the_only_granting_role_of_the_last_holder_is_last()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Admin, s.Viewer);

        Assert.True(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage, afterRevokingRoleId: s.Admin.Id));
    }

    [Fact]
    public async Task Revoking_one_of_two_granting_roles_is_not_last()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Admin, s.Auditor);

        Assert.False(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage, afterRevokingRoleId: s.Admin.Id));
    }

    [Fact]
    public async Task Revoking_a_non_granting_role_is_not_last()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var user = await AddUserAsync(s.Ctx, true, s.Admin, s.Viewer);

        Assert.False(await new UserRoleRepository(s.Ctx).IsLastActiveHolderAsync(user.Id, Manage, afterRevokingRoleId: s.Viewer.Id));
    }
}
