using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Talim.Erp.Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests.Authorization;

public sealed class UserRoleRevokerTests
{
    [Fact]
    public async Task Revokes_every_role_and_audits_each_with_its_key()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var a = Role.Create("partner-manager", null);
        var b = Role.Create("campaign-manager", null);
        ctx.Roles.AddRange(a, b);
        var userId = Guid.NewGuid();
        var otherUser = Guid.NewGuid();
        ctx.UserRoles.AddRange(UserRole.Create(userId, a.Id), UserRole.Create(userId, b.Id), UserRole.Create(otherUser, a.Id));
        await ctx.SaveChangesAsync();

        var actor = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
        var revoker = new UserRoleRevoker(new UserRoleRepository(ctx), new RoleRepository(ctx), new UserRoleAuditRepository(ctx));

        await revoker.RevokeAllAsync(userId, actor, now, CancellationToken.None);
        await ctx.SaveChangesAsync();

        Assert.Equal([otherUser], await ctx.UserRoles.Select(ur => ur.UserId).ToListAsync());
        var audit = await ctx.UserRoleAuditEntries.AsNoTracking().OrderBy(e => e.RoleKey).ToListAsync();
        Assert.Equal(["campaign-manager", "partner-manager"], audit.Select(e => e.RoleKey).ToArray());
        Assert.All(audit, e =>
        {
            Assert.Equal(userId, e.UserId);
            Assert.Equal(UserRoleAuditEntry.Revoked, e.Action);
            Assert.Equal(actor, e.ActorUserId);
            Assert.Equal(now, e.OccurredUtc);
        });
    }

    [Fact]
    public async Task User_without_roles_is_a_no_op()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var revoker = new UserRoleRevoker(new UserRoleRepository(ctx), new RoleRepository(ctx), new UserRoleAuditRepository(ctx));

        await revoker.RevokeAllAsync(Guid.NewGuid(), null, DateTimeOffset.UtcNow, CancellationToken.None);
        await ctx.SaveChangesAsync();

        Assert.Empty(await ctx.UserRoleAuditEntries.ToListAsync());
    }
}
