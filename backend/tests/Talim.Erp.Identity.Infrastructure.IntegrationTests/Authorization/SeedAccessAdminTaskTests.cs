using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Options;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Talim.Erp.Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using AuthzOptions = Talim.Erp.Identity.Infrastructure.Options.AuthorizationOptions;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests.Authorization;

public sealed class SeedAccessAdminTaskTests
{
    private const string RoleKey = "platform-admin";

    private static SeedAccessAdminTask BuildTask(IdentityDbContext ctx, AccessSeedOptions seed, string? bootstrapRole = RoleKey)
        => new(
            new UserRepository(ctx),
            new RoleRepository(ctx),
            new UserRoleRepository(ctx),
            new OptionsWrapper<AccessSeedOptions>(seed),
            new OptionsWrapper<AuthzOptions>(new AuthzOptions { BootstrapAdminRole = bootstrapRole }),
            TimeProvider.System,
            ctx,
            NullLogger<SeedAccessAdminTask>.Instance);

    private static async Task<Role> SeedRoleAsync(IdentityDbContext ctx)
    {
        var role = Role.Create(RoleKey, "Bootstrap admin role");
        ctx.Roles.Add(role);
        await ctx.SaveChangesAsync();
        return role;
    }

    private static async Task<User> SeedUserAsync(IdentityDbContext ctx, string externalId, string? email)
    {
        var user = User.Create(ExternalUserId.From(externalId), email ?? externalId, email, null, null, DateTimeOffset.UtcNow);
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Subject_not_synced_provisions_user_and_assigns_role()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var role = await SeedRoleAsync(ctx);

        const string sub = "kc-sub-123";
        await BuildTask(ctx, new AccessSeedOptions { SeedAdminSubject = sub }).RunAsync();

        var user = await ctx.Users.SingleAsync(u => u.ExternalId.Value == sub);
        Assert.NotNull(user);
        var assignment = await ctx.UserRoles.SingleAsync();
        Assert.Equal(user.Id, assignment.UserId);
        Assert.Equal(role.Id, assignment.RoleId);
    }

    [Fact]
    public async Task Subject_already_synced_assigns_without_new_user()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var role = await SeedRoleAsync(ctx);
        const string sub = "kc-sub-existing";
        var existing = await SeedUserAsync(ctx, sub, "admin@x.com");

        await BuildTask(ctx, new AccessSeedOptions { SeedAdminSubject = sub }).RunAsync();

        Assert.Equal(1, await ctx.Users.CountAsync());
        var assignment = await ctx.UserRoles.SingleAsync();
        Assert.Equal(existing.Id, assignment.UserId);
        Assert.Equal(role.Id, assignment.RoleId);
    }

    [Fact]
    public async Task Rerun_is_idempotent()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        await SeedRoleAsync(ctx);
        var seed = new AccessSeedOptions { SeedAdminSubject = "kc-sub-idem" };

        await BuildTask(ctx, seed).RunAsync();
        await BuildTask(ctx, seed).RunAsync();

        Assert.Equal(1, await ctx.UserRoles.CountAsync());
        Assert.Equal(1, await ctx.Users.CountAsync());
    }

    [Fact]
    public async Task Bootstrap_role_missing_is_noop_and_does_not_throw()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        // No role seeded.
        await BuildTask(ctx, new AccessSeedOptions { SeedAdminSubject = "kc-sub-x" }).RunAsync();

        Assert.Equal(0, await ctx.UserRoles.CountAsync());
        Assert.Equal(0, await ctx.Users.CountAsync());
    }

    [Fact]
    public async Task Email_matches_synced_user_assigns_role()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var role = await SeedRoleAsync(ctx);
        var user = await SeedUserAsync(ctx, "ext-email", "Admin@Example.com");

        // Configured email differs in case — must still match (case-insensitive).
        await BuildTask(ctx, new AccessSeedOptions { SeedAdminEmails = ["admin@example.com"] }).RunAsync();

        var assignment = await ctx.UserRoles.SingleAsync();
        Assert.Equal(user.Id, assignment.UserId);
        Assert.Equal(role.Id, assignment.RoleId);
    }

    [Fact]
    public async Task Email_not_synced_is_skipped_without_provisioning()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        await SeedRoleAsync(ctx);

        await BuildTask(ctx, new AccessSeedOptions { SeedAdminEmails = ["ghost@example.com"] }).RunAsync();

        Assert.Equal(0, await ctx.Users.CountAsync());
        Assert.Equal(0, await ctx.UserRoles.CountAsync());
    }

    [Fact]
    public async Task Subject_and_email_same_user_grants_once()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        await SeedRoleAsync(ctx);
        const string sub = "ext-dup";
        await SeedUserAsync(ctx, sub, "dup@example.com");

        await BuildTask(ctx, new AccessSeedOptions
        {
            SeedAdminSubject = sub,
            SeedAdminEmails = ["dup@example.com"]
        }).RunAsync();

        Assert.Equal(1, await ctx.UserRoles.CountAsync());
    }

    private static async Task<User> SeedDeletedUserAsync(IdentityDbContext ctx, string externalId, string? email)
    {
        var user = await SeedUserAsync(ctx, externalId, email);
        user.Delete(null, DateTimeOffset.UtcNow);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();
        return user;
    }

    [Fact]
    public async Task Deleted_seed_subject_is_skipped_without_placeholder_or_grant()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        await SeedRoleAsync(ctx);
        await SeedDeletedUserAsync(ctx, "kc-sub-gone", "gone@x.com");

        await BuildTask(ctx, new AccessSeedOptions { SeedAdminSubject = "kc-sub-gone" }).RunAsync();
        ctx.ChangeTracker.Clear();

        Assert.Equal(1, await ctx.Users.IgnoreQueryFilters().CountAsync());
        Assert.Empty(await ctx.UserRoles.ToListAsync());
    }

    [Fact]
    public async Task Deleted_seed_email_is_not_granted()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        await SeedRoleAsync(ctx);
        await SeedDeletedUserAsync(ctx, "kc-sub-mail", "gone@x.com");

        await BuildTask(ctx, new AccessSeedOptions { SeedAdminEmails = ["gone@x.com"] }).RunAsync();

        Assert.Empty(await ctx.UserRoles.ToListAsync());
    }
}
