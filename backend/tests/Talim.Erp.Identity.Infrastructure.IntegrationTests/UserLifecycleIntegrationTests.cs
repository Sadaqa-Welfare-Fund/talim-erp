using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeactivateUser;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeleteUser;
using Talim.Erp.Identity.Application.Features.Users.Commands.ReactivateUser;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Talim.Erp.Identity.Infrastructure.Services;
using Talim.Erp.SharedKernel.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests;

/// <summary>Lifecycle handlers against the real SQLite store (directory mocked). Handlers stage; the test commits.</summary>
public sealed class UserLifecycleIntegrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record World(IdentityDbContext Ctx, User Actor, User Target, Role Admin, Role Viewer, CurrentUserContext CurrentUser);

    private static async Task<World> SeedAsync()
    {
        var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var manage = Permission.Create("authz.manage", null, isSystem: true);
        var admin = Role.Create("platform-admin", null);
        var viewer = Role.Create("viewer", null);
        ctx.Permissions.Add(manage);
        ctx.Roles.AddRange(admin, viewer);
        ctx.RolePermissions.Add(RolePermission.Create(admin.Id, manage.Id));

        var actor = User.Create(ExternalUserId.From("kc-actor"), "actor", null, null, null, Now);
        var target = User.Create(ExternalUserId.From("kc-target"), "target", null, null, null, Now);
        ctx.Users.AddRange(actor, target);
        ctx.UserRoles.AddRange(
            UserRole.Create(actor.Id, admin.Id),
            UserRole.Create(target.Id, admin.Id),
            UserRole.Create(target.Id, viewer.Id));
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var currentUser = new CurrentUserContext();
        currentUser.Resolve(actor.Id);
        return new World(ctx, actor, target, admin, viewer, currentUser);
    }

    private static UserRoleRevoker Revoker(IdentityDbContext ctx) =>
        new(new UserRoleRepository(ctx), new RoleRepository(ctx), new UserRoleAuditRepository(ctx));

    [Fact]
    public async Task Deactivate_persists_inactive_user_revoked_roles_and_both_audits()
    {
        var w = await SeedAsync();
        await using var _ = w.Ctx;
        var directory = new Mock<IExternalDirectoryClient>();
        var seed = new Mock<ISeedAdminPolicy>();

        var handler = new DeactivateUserCommandHandler(
            new UserRepository(w.Ctx), new UserRoleRepository(w.Ctx), seed.Object, directory.Object, Revoker(w.Ctx),
            new UserLifecycleAuditRepository(w.Ctx), w.CurrentUser, new FakeTimeProvider(Now),
            NullLogger<DeactivateUserCommandHandler>.Instance);

        var result = await handler.Handle(new DeactivateUserCommand(w.Target.Id), CancellationToken.None);
        await w.Ctx.SaveChangesAsync();
        w.Ctx.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        Assert.False((await w.Ctx.Users.SingleAsync(u => u.Id == w.Target.Id)).IsActive);
        Assert.Empty(await w.Ctx.UserRoles.Where(ur => ur.UserId == w.Target.Id).ToListAsync());

        var revoked = await w.Ctx.UserRoleAuditEntries.Where(e => e.UserId == w.Target.Id).OrderBy(e => e.RoleKey).ToListAsync();
        Assert.Equal(["platform-admin", "viewer"], revoked.Select(e => e.RoleKey).ToArray());
        Assert.All(revoked, e => Assert.Equal((UserRoleAuditEntry.Revoked, (Guid?)w.Actor.Id), (e.Action, e.ActorUserId)));

        var lifecycle = await w.Ctx.UserLifecycleAuditEntries.SingleAsync();
        Assert.Equal((w.Target.Id, UserLifecycleAuditEntry.Deactivated, (Guid?)w.Actor.Id, Now),
            (lifecycle.UserId, lifecycle.Action, lifecycle.ActorUserId, lifecycle.OccurredUtc));
        directory.Verify(d => d.SetUserEnabledAsync("kc-target", false, It.IsAny<CancellationToken>()), Times.Once);
        directory.Verify(d => d.LogoutUserAsync("kc-target", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Deactivating_the_last_access_manager_is_refused()
    {
        var w = await SeedAsync();
        await using var _ = w.Ctx;
        // Make the actor lose the manager role so the target is the only holder left.
        w.Ctx.UserRoles.RemoveRange(w.Ctx.UserRoles.Where(ur => ur.UserId == w.Actor.Id));
        await w.Ctx.SaveChangesAsync();
        var directory = new Mock<IExternalDirectoryClient>(MockBehavior.Strict);

        var handler = new DeactivateUserCommandHandler(
            new UserRepository(w.Ctx), new UserRoleRepository(w.Ctx), new Mock<ISeedAdminPolicy>().Object, directory.Object,
            Revoker(w.Ctx), new UserLifecycleAuditRepository(w.Ctx), w.CurrentUser, new FakeTimeProvider(Now),
            NullLogger<DeactivateUserCommandHandler>.Instance);

        var result = await handler.Handle(new DeactivateUserCommand(w.Target.Id), CancellationToken.None);

        Assert.Equal(UserLifecycleMessages.LastAccessManager, Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Reactivate_persists_active_user_with_no_roles()
    {
        var w = await SeedAsync();
        await using var _ = w.Ctx;
        // Inactive with a leftover role (e.g. disabled from the Keycloak console, then synced).
        var target = await w.Ctx.Users.SingleAsync(u => u.Id == w.Target.Id);
        target.Deactivate();
        await w.Ctx.SaveChangesAsync();
        w.Ctx.ChangeTracker.Clear();

        var handler = new ReactivateUserCommandHandler(
            new UserRepository(w.Ctx), new Mock<IExternalDirectoryClient>().Object, Revoker(w.Ctx),
            new UserLifecycleAuditRepository(w.Ctx), w.CurrentUser, new FakeTimeProvider(Now),
            NullLogger<ReactivateUserCommandHandler>.Instance);

        var result = await handler.Handle(new ReactivateUserCommand(w.Target.Id), CancellationToken.None);
        await w.Ctx.SaveChangesAsync();
        w.Ctx.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        Assert.True((await w.Ctx.Users.SingleAsync(u => u.Id == w.Target.Id)).IsActive);
        Assert.Empty(await w.Ctx.UserRoles.Where(ur => ur.UserId == w.Target.Id).ToListAsync());
        Assert.Equal(UserLifecycleAuditEntry.Reactivated, (await w.Ctx.UserLifecycleAuditEntries.SingleAsync()).Action);
    }

    [Fact]
    public async Task Delete_soft_deletes_hides_the_user_and_keeps_history()
    {
        var w = await SeedAsync();
        await using var _ = w.Ctx;
        var directory = new Mock<IExternalDirectoryClient>();

        var handler = new DeleteUserCommandHandler(
            new UserRepository(w.Ctx), new UserRoleRepository(w.Ctx), new Mock<ISeedAdminPolicy>().Object, directory.Object,
            Revoker(w.Ctx), new UserLifecycleAuditRepository(w.Ctx), w.CurrentUser, new FakeTimeProvider(Now),
            NullLogger<DeleteUserCommandHandler>.Instance);

        var result = await handler.Handle(new DeleteUserCommand(w.Target.Id), CancellationToken.None);
        await w.Ctx.SaveChangesAsync();
        w.Ctx.ChangeTracker.Clear();

        Assert.True(result.IsSuccess);
        Assert.False(await w.Ctx.Users.AnyAsync(u => u.Id == w.Target.Id));
        var row = await w.Ctx.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == w.Target.Id);
        Assert.True(row.IsDeleted);
        Assert.Equal(w.Actor.Id.ToString(), row.DeletedBy);
        Assert.Empty(await w.Ctx.UserRoles.Where(ur => ur.UserId == w.Target.Id).ToListAsync());
        Assert.Equal(2, await w.Ctx.UserRoleAuditEntries.CountAsync(e => e.UserId == w.Target.Id && e.Action == UserRoleAuditEntry.Revoked));
        Assert.Equal(UserLifecycleAuditEntry.Deleted, (await w.Ctx.UserLifecycleAuditEntries.SingleAsync()).Action);
        directory.Verify(d => d.DeleteUserAsync("kc-target", It.IsAny<CancellationToken>()), Times.Once);

        // A retry converges: already deleted → success, no second Keycloak call.
        var retry = await handler.Handle(new DeleteUserCommand(w.Target.Id), CancellationToken.None);
        Assert.True(retry.IsSuccess);
        directory.Verify(d => d.DeleteUserAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
