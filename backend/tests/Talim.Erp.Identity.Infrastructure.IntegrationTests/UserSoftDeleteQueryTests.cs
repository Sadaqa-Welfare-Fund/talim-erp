using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Talim.Erp.Identity.Infrastructure.Services;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests;

/// <summary>
/// Which read paths see a soft-deleted user: history (display names) and the lifecycle/seed/me lookups do; access,
/// lists, pickers and notifications treat a deleted user as absent.
/// </summary>
public sealed class UserSoftDeleteQueryTests
{
    private static async Task<(IdentityDbContext Ctx, User Live, User Deleted)> SeedAsync()
    {
        var ctx = await TestIdentityDbContextFactory.CreateAsync();
        var live = User.Create(ExternalUserId.From("ext-live"), "live", "live@x.com", "Live", "One", DateTimeOffset.UtcNow);
        var deleted = User.Create(ExternalUserId.From("ext-gone"), "gone", "gone@x.com", "Gone", "Person", DateTimeOffset.UtcNow);
        deleted.Delete(null, DateTimeOffset.UtcNow);
        ctx.Users.AddRange(live, deleted);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();
        return (ctx, live, deleted);
    }

    private static UserLookupService Lookup(IdentityDbContext ctx) =>
        new(new UserRepository(ctx), new Mock<IExternalDirectoryClient>().Object);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Paged_list_never_returns_deleted_users(bool includeInactive)
    {
        var (ctx, live, _) = await SeedAsync();
        await using var _ctx = ctx;

        var (items, total) = await new UserRepository(ctx).ListPagedAsync(1, 20, null, null, includeInactive, default);

        Assert.Equal([live.Id], items.Select(u => u.Id).ToArray());
        Assert.Equal(1, total);
    }

    [Fact]
    public async Task Display_names_still_resolve_deleted_users_for_history()
    {
        var (ctx, live, deleted) = await SeedAsync();
        await using var _ctx = ctx;

        var names = await Lookup(ctx).GetDisplayNamesAsync([live.Id, deleted.Id]);

        Assert.Equal("Gone Person", names[deleted.Id]);
        Assert.Equal("Live One", names[live.Id]);
    }

    [Fact]
    public async Task Access_and_notification_lookups_treat_deleted_as_absent()
    {
        var (ctx, _, deleted) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);
        var lookup = Lookup(ctx);

        Assert.Null(await repo.GetByIdAsync(deleted.Id));
        Assert.Null(await repo.GetByExternalIdAsync("ext-gone"));
        Assert.False(await lookup.IsActiveUserAsync(deleted.Id));
        Assert.Null(await lookup.GetEmailAsync(deleted.Id));
        Assert.Null(await lookup.GetExternalIdByLocalIdAsync(deleted.Id));
        Assert.Null(await lookup.GetLocalIdByExternalIdAsync("ext-gone"));
    }

    [Fact]
    public async Task Including_deleted_lookups_return_the_deleted_user()
    {
        var (ctx, _, deleted) = await SeedAsync();
        await using var _ctx = ctx;
        var repo = new UserRepository(ctx);

        Assert.True((await repo.GetByIdIncludingDeletedAsync(deleted.Id))!.IsDeleted);
        Assert.True((await repo.GetByExternalIdIncludingDeletedAsync("ext-gone"))!.IsDeleted);
    }
}
