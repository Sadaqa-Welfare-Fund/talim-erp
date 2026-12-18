using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests.Authorization;

public sealed class UserRoleRepositoryTests
{
    [Fact]
    public async Task Duplicate_user_role_pair_violates_unique_index()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();

        var role = Role.Create("partner-manager", null);
        await new RoleRepository(ctx).AddAsync(role, default);
        await ctx.SaveChangesAsync();

        var userId = Guid.NewGuid();
        var repo = new UserRoleRepository(ctx);
        await repo.AddAsync(UserRole.Create(userId, role.Id), default);
        await ctx.SaveChangesAsync();

        await repo.AddAsync(UserRole.Create(userId, role.Id), default);

        await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task Lists_and_gets_assignments_by_user()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();

        var role = Role.Create("partner-manager", null);
        await new RoleRepository(ctx).AddAsync(role, default);
        await ctx.SaveChangesAsync();

        var userId = Guid.NewGuid();
        var repo = new UserRoleRepository(ctx);
        await repo.AddAsync(UserRole.Create(userId, role.Id), default);
        await ctx.SaveChangesAsync();

        var list = await repo.ListByUserIdAsync(userId, default);
        Assert.Single(list);

        var found = await repo.GetAsync(userId, role.Id, default);
        Assert.NotNull(found);

        var missing = await repo.GetAsync(Guid.NewGuid(), role.Id, default);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Lists_role_keys_for_user()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();

        var roleA = Role.Create("partner-manager", null);
        var roleB = Role.Create("campaign-manager", null);
        var roleRepo = new RoleRepository(ctx);
        await roleRepo.AddAsync(roleA, default);
        await roleRepo.AddAsync(roleB, default);
        await ctx.SaveChangesAsync();

        var userId = Guid.NewGuid();
        var repo = new UserRoleRepository(ctx);
        await repo.AddAsync(UserRole.Create(userId, roleA.Id), default);
        await repo.AddAsync(UserRole.Create(userId, roleB.Id), default);
        // A different user's assignment must not leak into the result.
        await repo.AddAsync(UserRole.Create(Guid.NewGuid(), roleA.Id), default);
        await ctx.SaveChangesAsync();

        var keys = await repo.ListRoleKeysByUserIdAsync(userId, default);

        Assert.Equal(2, keys.Count);
        Assert.Contains("partner-manager", keys);
        Assert.Contains("campaign-manager", keys);
    }

    [Fact]
    public async Task Lists_empty_role_keys_when_user_has_none()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var keys = await new UserRoleRepository(ctx).ListRoleKeysByUserIdAsync(Guid.NewGuid(), default);
        Assert.Empty(keys);
    }

    [Fact]
    public async Task AnyByRoleId_reflects_assignments()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var role = Role.Create("partner-manager", null);
        await new RoleRepository(ctx).AddAsync(role, default);
        await ctx.SaveChangesAsync();

        var repo = new UserRoleRepository(ctx);
        Assert.False(await repo.AnyByRoleIdAsync(role.Id, default));

        await repo.AddAsync(UserRole.Create(Guid.NewGuid(), role.Id), default);
        await ctx.SaveChangesAsync();

        Assert.True(await repo.AnyByRoleIdAsync(role.Id, default));
    }

    [Fact]
    public async Task ListRoleKeysByUserIds_groups_per_user()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var roleA = Role.Create("partner-manager", null);
        var roleB = Role.Create("campaign-manager", null);
        var roleRepo = new RoleRepository(ctx);
        await roleRepo.AddAsync(roleA, default);
        await roleRepo.AddAsync(roleB, default);
        await ctx.SaveChangesAsync();

        var u1 = Guid.NewGuid();
        var u2 = Guid.NewGuid();
        var repo = new UserRoleRepository(ctx);
        await repo.AddAsync(UserRole.Create(u1, roleA.Id), default);
        await repo.AddAsync(UserRole.Create(u1, roleB.Id), default);
        await repo.AddAsync(UserRole.Create(u2, roleA.Id), default);
        await ctx.SaveChangesAsync();

        var map = await repo.ListRoleKeysByUserIdsAsync([u1, u2, Guid.NewGuid()], default);

        Assert.Equal(2, map[u1].Count);
        Assert.Contains("partner-manager", map[u1]);
        Assert.Contains("campaign-manager", map[u1]);
        Assert.Equal(["partner-manager"], map[u2]);   // no leak of u1's extra role
    }
}
