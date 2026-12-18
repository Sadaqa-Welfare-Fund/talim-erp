using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests;

public sealed class UserListFilterTests
{
    private static async Task<(IdentityDbContext ctx, Guid roleId, User alice)> SeedAsync()
    {
        var ctx = await TestIdentityDbContextFactory.CreateAsync();

        var alice = User.Create(ExternalUserId.From("ext-alice"), "alice", "alice@x.com", "Alice", null, DateTimeOffset.UtcNow);
        var bob = User.Create(ExternalUserId.From("ext-bob"), "bob", "bob@y.com", "Bob", null, DateTimeOffset.UtcNow);
        var carol = User.Create(ExternalUserId.From("ext-carol"), "carol", "carol@x.com", "Carol", null, DateTimeOffset.UtcNow);
        carol.Deactivate();
        ctx.Users.AddRange(alice, bob, carol);

        var role = Role.Create("partner-manager", null);
        ctx.Roles.Add(role);
        await ctx.SaveChangesAsync();

        ctx.UserRoles.Add(UserRole.Create(alice.Id, role.Id));
        await ctx.SaveChangesAsync();

        return (ctx, role.Id, alice);
    }

    [Fact]
    public async Task Search_matches_username_or_email()
    {
        var (ctx, _, _) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);

        var (items, total) = await repo.ListPagedAsync(1, 20, "ali", null, includeInactive: false, default);

        Assert.Equal(1, total);
        Assert.Equal("alice", Assert.Single(items).Username);
    }

    [Fact]
    public async Task Role_filter_restricts_to_assignees()
    {
        var (ctx, roleId, _) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);

        var (items, total) = await repo.ListPagedAsync(1, 20, null, roleId, includeInactive: false, default);

        Assert.Equal(1, total);
        Assert.Equal("alice", Assert.Single(items).Username);
    }

    [Fact]
    public async Task IncludeInactive_toggles_deactivated()
    {
        var (ctx, _, _) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);

        var active = await repo.ListPagedAsync(1, 20, null, null, includeInactive: false, default);
        Assert.Equal(2, active.TotalCount); // alice + bob (carol inactive)

        var all = await repo.ListPagedAsync(1, 20, null, null, includeInactive: true, default);
        Assert.Equal(3, all.TotalCount); // + carol
    }

    [Fact]
    public async Task Filters_combine_with_and()
    {
        var (ctx, roleId, _) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);

        // role=partner-manager AND search "bob" → bob has no role → empty
        var (items, total) = await repo.ListPagedAsync(1, 20, "bob", roleId, includeInactive: false, default);
        Assert.Equal(0, total);
        Assert.Empty(items);
    }

    [Fact]
    public async Task No_filter_returns_active_only()
    {
        var (ctx, _, _) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);

        var (_, total) = await repo.ListPagedAsync(1, 20, null, null, includeInactive: false, default);
        Assert.Equal(2, total);
    }
}
