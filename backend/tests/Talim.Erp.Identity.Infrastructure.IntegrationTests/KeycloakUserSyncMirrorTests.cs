using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Jobs;
using Talim.Erp.Identity.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Quartz;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests;

/// <summary>
/// ADR-0009 mirror: <see cref="KeycloakUserSyncJob"/> upserts Keycloak users into the local <c>Users</c> table
/// (create/update, incl. active state), grants no baseline role, and records a sync issue on failure.
/// </summary>
public sealed class KeycloakUserSyncMirrorTests
{
    private static KeycloakOptions LinkedOptions() =>
        new() { BaseUrl = "http://keycloak", Realm = "demo", ClientId = "c", ClientSecret = "s" };

    private static async Task RunAsync(SharedConnectionHarness harness, params ExternalUser[] users)
        => await RunWithClientAsync(harness, StubReturning(users.ToList()));

    private static Mock<IExternalDirectoryClient> StubReturning(List<ExternalUser> users)
    {
        var dir = new Mock<IExternalDirectoryClient>();
        dir.Setup(d => d.GetUsersPagedAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int first, int _, CancellationToken _) =>
                Task.FromResult(first == 0 ? users : new List<ExternalUser>()));
        return dir;
    }

    private static Task RunWithClientAsync(SharedConnectionHarness harness, Mock<IExternalDirectoryClient> dir)
        => RunWithClientAsync(harness, dir, NullLogger<KeycloakUserSyncJob>.Instance);

    private static async Task RunWithClientAsync(
        SharedConnectionHarness harness, Mock<IExternalDirectoryClient> dir, ILogger<KeycloakUserSyncJob> logger)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        harness.RegisterDbContext(services);
        services.AddScoped(_ => dir.Object);
        await using var provider = services.BuildServiceProvider();

        var job = new KeycloakUserSyncJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(new IdentitySyncOptions()),
            Microsoft.Extensions.Options.Options.Create(LinkedOptions()),
            TimeProvider.System,
            logger);

        var ctx = new Mock<IJobExecutionContext>();
        ctx.Setup(c => c.CancellationToken).Returns(CancellationToken.None);

        await job.Execute(ctx.Object);
    }

    [Fact]
    public async Task New_keycloak_user_is_created_locally_with_no_role()
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();

        await RunAsync(harness, new ExternalUser("ext-1", "alice", "alice@x.com", "Alice", "Doe", Enabled: true));

        var users = await harness.Context.Users.AsNoTracking().ToListAsync();
        var user = Assert.Single(users);
        Assert.Equal("ext-1", user.ExternalId.Value);
        Assert.Equal("alice", user.Username);
        Assert.True(user.IsActive);

        // Fail-closed: mirrored user holds no role.
        Assert.Empty(await harness.Context.UserRoles.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Existing_user_is_updated_from_keycloak()
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();
        harness.Context.Users.Add(User.Create(ExternalUserId.From("ext-1"), "oldname", "old@x.com", null, null, DateTimeOffset.UtcNow));
        await harness.Context.SaveChangesAsync();

        await RunAsync(harness, new ExternalUser("ext-1", "newname", "new@x.com", "New", "Name", Enabled: true));

        var user = await harness.Context.Users.AsNoTracking().SingleAsync(u => u.ExternalId.Value == "ext-1");
        Assert.Equal("newname", user.Username);
        Assert.Equal("new@x.com", user.Email);
        Assert.Equal(1, await harness.Context.Users.CountAsync());
    }

    [Fact]
    public async Task Disabled_keycloak_user_is_mirrored_as_inactive()
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();

        await RunAsync(harness, new ExternalUser("ext-2", "bob", "bob@x.com", null, null, Enabled: false));

        var user = await harness.Context.Users.AsNoTracking().SingleAsync(u => u.ExternalId.Value == "ext-2");
        Assert.False(user.IsActive);
    }

    [Fact]
    public async Task Directory_failure_records_issue_and_writes_no_users()
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();

        var dir = new Mock<IExternalDirectoryClient>();
        dir.Setup(d => d.GetUsersPagedAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("keycloak unreachable"));

        await Assert.ThrowsAsync<JobExecutionException>(() => RunWithClientAsync(harness, dir));

        Assert.Empty(await harness.Context.Users.AsNoTracking().ToListAsync());
        Assert.NotEmpty(await harness.Context.IdentitySyncIssues.AsNoTracking().ToListAsync());
    }

    private sealed class CapturingLogger : ILogger<KeycloakUserSyncJob>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task Deleted_user_still_in_keycloak_is_not_recreated_nor_reactivated()
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();
        var gone = User.Create(ExternalUserId.From("ext-gone"), "gone", "gone@x.com", null, null, DateTimeOffset.UtcNow);
        gone.Delete(null, DateTimeOffset.UtcNow);
        harness.Context.Users.Add(gone);
        await harness.Context.SaveChangesAsync();

        await RunAsync(harness, new ExternalUser("ext-gone", "gone", "gone@x.com", null, null, Enabled: true));

        var rows = await harness.Context.Users.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        var row = Assert.Single(rows);
        Assert.True(row.IsDeleted);
        Assert.False(row.IsActive);
        var history = await harness.Context.IdentitySyncHistories.AsNoTracking().SingleAsync();
        Assert.True(history.Succeeded);
    }

    [Fact]
    public async Task Active_local_user_missing_from_keycloak_is_logged_as_orphan_not_deleted()
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();
        var orphan = User.Create(ExternalUserId.From("ext-orphan"), "orphan", null, null, null, DateTimeOffset.UtcNow);
        harness.Context.Users.Add(orphan);
        await harness.Context.SaveChangesAsync();
        var logger = new CapturingLogger();

        await RunWithClientAsync(harness,
            StubReturning([new ExternalUser("ext-live", "live", null, null, null, Enabled: true)]), logger);

        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("1", warning.Message);
        Assert.Contains(orphan.Id.ToString(), warning.Message);
        var stillThere = await harness.Context.Users.AsNoTracking().SingleAsync(u => u.Id == orphan.Id);
        Assert.True(stillThere.IsActive);
    }
}
