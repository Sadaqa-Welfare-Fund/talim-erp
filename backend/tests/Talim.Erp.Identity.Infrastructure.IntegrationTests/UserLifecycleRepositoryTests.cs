using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests;

public sealed class UserLifecycleRepositoryTests
{
    [Fact]
    public async Task Audit_entries_persist_and_list_newest_first_per_user()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var repo = new UserLifecycleAuditRepository(ctx);
        var userId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

        repo.Add(UserLifecycleAuditEntry.Record(userId, UserLifecycleAuditEntry.Deactivated, null, t0));
        repo.Add(UserLifecycleAuditEntry.Record(userId, UserLifecycleAuditEntry.Reactivated, null, t0.AddHours(1)));
        repo.Add(UserLifecycleAuditEntry.Record(Guid.NewGuid(), UserLifecycleAuditEntry.Deleted, null, t0));
        await ctx.SaveChangesAsync();

        var list = await repo.ListByUserIdAsync(userId);

        Assert.Equal(
            [UserLifecycleAuditEntry.Reactivated, UserLifecycleAuditEntry.Deactivated],
            list.Select(e => e.Action).ToArray());
    }

    [Fact]
    public async Task GetByIdIncludingDeletedAsync_returns_a_tracked_user()
    {
        await using var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var user = User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), "jdoe", null, null, null, DateTimeOffset.UtcNow);
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var loaded = await new UserRepository(ctx).GetByIdIncludingDeletedAsync(user.Id);

        Assert.NotNull(loaded);
        loaded.Deactivate();
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();
        Assert.False((await ctx.Users.FindAsync(user.Id))!.IsActive);
    }
}
