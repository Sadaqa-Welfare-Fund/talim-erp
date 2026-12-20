using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Notifications.Infrastructure.Repositories;

namespace Talim.Erp.Notifications.Infrastructure.IntegrationTests.Preferences;

public class NotificationPreferenceRepositoryIntegrationTests
{
    private static readonly Guid SampleUserId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid OtherUserId = new("44444444-4444-4444-4444-444444444444");

    [Fact]
    public async Task GetByUserAndChannelAsync_ReturnsStoredPreference()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationPreferenceRepository(database.Context);

        var preference = NotificationPreference.Create(SampleUserId, NotificationChannel.InApp, isEnabled: true, nowUtc: DateTimeOffset.UtcNow);
        await repository.AddAsync(preference, CancellationToken.None);
        // Repositories stage only; flush via the context (TransactionBehavior owns this in production).
        await database.Context.SaveChangesAsync(CancellationToken.None);

        var retrieved = await repository.GetByUserAndChannelAsync(SampleUserId, NotificationChannel.InApp, CancellationToken.None);

        Assert.NotNull(retrieved);
        Assert.Equal(preference.Id, retrieved!.Id);
        Assert.True(retrieved.IsEnabled);
    }

    [Fact]
    public async Task GetByUserAndChannelAsync_ReturnsNull_WhenNotFound()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationPreferenceRepository(database.Context);

        var result = await repository.GetByUserAndChannelAsync(SampleUserId, NotificationChannel.Email, CancellationToken.None);

        Assert.Null(result);
    }

    /// <summary>The read behind the preferences screen: every channel the user has stored, in one query, and
    /// nobody else's rows. It replaced a per-channel lookup, so this is where the swap is checked against a
    /// real database rather than an evaluated in-memory list.</summary>
    [Fact]
    public async Task ListByUserAsync_ReturnsEveryChannelForTheUserOnly()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationPreferenceRepository(database.Context);
        var nowUtc = DateTimeOffset.UtcNow;

        await repository.AddAsync(
            NotificationPreference.Create(SampleUserId, NotificationChannel.Email, isEnabled: false, nowUtc),
            CancellationToken.None);
        await repository.AddAsync(
            NotificationPreference.Create(SampleUserId, NotificationChannel.InApp, isEnabled: true, nowUtc),
            CancellationToken.None);
        await repository.AddAsync(
            NotificationPreference.Create(OtherUserId, NotificationChannel.Sms, isEnabled: false, nowUtc),
            CancellationToken.None);
        // Repositories stage only; flush via the context (TransactionBehavior owns this in production).
        await database.Context.SaveChangesAsync(CancellationToken.None);

        var preferences = await repository.ListByUserAsync(SampleUserId, CancellationToken.None);

        Assert.Equal(2, preferences.Count);
        Assert.Contains(preferences, preference => preference.Channel == NotificationChannel.Email && !preference.IsEnabled);
        Assert.Contains(preferences, preference => preference.Channel == NotificationChannel.InApp && preference.IsEnabled);
        Assert.DoesNotContain(preferences, preference => preference.UserId == OtherUserId);
    }

    [Fact]
    public async Task ListByUserAsync_ReturnsEmpty_WhenTheUserHasStoredNothing()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationPreferenceRepository(database.Context);

        var preferences = await repository.ListByUserAsync(SampleUserId, CancellationToken.None);

        Assert.Empty(preferences);
    }
}
