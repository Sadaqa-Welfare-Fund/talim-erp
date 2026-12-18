using Talim.Erp.Identity.Application.Features.Authorization.Commands.AssignUserRole;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.RevokeUserRole;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Talim.Erp.SharedKernel.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests.Authorization;

public sealed class UserRoleAuditIntegrationTests
{
    [Fact]
    public async Task Assign_persists_userrole_and_audit_together()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();

        var role = Role.Create("partner-manager", null);
        var user = User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), "jdoe", "jdoe@x.com", null, null, DateTimeOffset.UtcNow);
        ctx.Roles.Add(role);
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();

        var actorId = Guid.NewGuid();
        var currentUser = new CurrentUserContext();
        currentUser.Resolve(actorId);

        var handler = new AssignUserRoleCommandHandler(
            new UserRepository(ctx),
            new RoleRepository(ctx),
            new UserRoleRepository(ctx),
            new UserRoleAuditRepository(ctx),
            currentUser,
            TimeProvider.System);

        var result = await handler.Handle(new AssignUserRoleCommand(user.Id, "partner-manager"), CancellationToken.None);
        // Handlers stage; the transaction behavior normally commits. Drive the real save here.
        await ctx.SaveChangesAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, await ctx.UserRoles.CountAsync());

        var audit = await ctx.UserRoleAuditEntries.AsNoTracking().SingleAsync();
        Assert.Equal(user.Id, audit.UserId);
        Assert.Equal(role.Id, audit.RoleId);
        Assert.Equal("partner-manager", audit.RoleKey);
        Assert.Equal(UserRoleAuditEntry.Assigned, audit.Action);
        Assert.Equal(actorId, audit.ActorUserId);
    }

    [Fact]
    public async Task Revoking_the_last_managers_role_is_refused_and_nothing_changes()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var manage = Permission.Create("authz.manage", null, isSystem: true);
        var role = Role.Create("platform-admin", null);
        var user = User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), "admin", null, null, null, DateTimeOffset.UtcNow);
        ctx.Permissions.Add(manage);
        ctx.Roles.Add(role);
        ctx.RolePermissions.Add(RolePermission.Create(role.Id, manage.Id));
        ctx.Users.Add(user);
        ctx.UserRoles.Add(UserRole.Create(user.Id, role.Id));
        await ctx.SaveChangesAsync();

        var currentUser = new CurrentUserContext();
        currentUser.Resolve(user.Id);
        var handler = new RevokeUserRoleCommandHandler(
            new UserRoleRepository(ctx), new RoleRepository(ctx), new UserRoleAuditRepository(ctx), currentUser, TimeProvider.System);

        var result = await handler.Handle(new RevokeUserRoleCommand(user.Id, role.Id), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(1, await ctx.UserRoles.CountAsync());
        Assert.Empty(await ctx.UserRoleAuditEntries.ToListAsync());
    }
}
