using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.Specifications;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.Notifications.Infrastructure.Repositories;
using Talim.Erp.Notifications.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Notifications.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Notifications.Infrastructure.IntegrationTests.Notifications;

public class NotificationRepositoryIntegrationTests
{
    [Fact]
    public async Task AddAsync_PersistsNotification_WithOwnedRecipient()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationRepository(database.Context);

        var notification = Notification.Queue(
            NotificationChannel.Email,
            NotificationRecipient.Create("user-123", "user@example.com", null),
            "Subject",
            "Body",
            templateKey: null,
            metadataJson: "{\"key\":\"value\"}",
            nowUtc: DateTimeOffset.UtcNow,
            scheduledSendUtc: DateTimeOffset.UtcNow,
            correlationId: "corr-1");

        await repository.AddAsync(notification, CancellationToken.None);
        // Repositories now stage only; flush via the context (the unit-of-work boundary that
        // TransactionBehavior owns in production). See EfRepository.SaveChangesAsync.
        await database.Context.SaveChangesAsync(CancellationToken.None);

        var stored = await database.Context.Notifications
            .Include(n => n.Recipient)
            .SingleAsync();

        Assert.Equal(notification.Id, stored.Id);
        Assert.Equal("user-123", stored.Recipient.UserId);
        Assert.Equal("Subject", stored.Subject);
        Assert.Equal("corr-1", stored.CorrelationId);
    }

    /// <summary>
    /// The inbox specification against a real provider. It used to assert the opposite of what it asserts
    /// now — its matching row was an <c>Email</c> notification, because the specification filtered on the
    /// recipient alone. The inbox is in-app only, so the email row is the one that must be excluded, and the
    /// unit tests prove the predicate while this proves it translates to SQL.
    /// </summary>
    [Fact]
    public async Task ListAsync_WithSpecification_ReturnsOnlyTheUsersInAppNotifications()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationRepository(database.Context);

        var matching = Notification.Queue(
            NotificationChannel.InApp,
            NotificationRecipient.Create("user-123", "user@example.com", null),
            "Subject",
            "Body",
            null,
            null,
            DateTimeOffset.UtcNow);

        // Same user, wrong channel: a delivery record rather than a message in their inbox.
        var email = Notification.Queue(
            NotificationChannel.Email,
            NotificationRecipient.Create("user-123", "user@example.com", null),
            "Emailed",
            "Email body",
            null,
            null,
            DateTimeOffset.UtcNow);

        var other = Notification.Queue(
            NotificationChannel.InApp,
            NotificationRecipient.Create("user-456", null, "+13335557777"),
            "Other",
            "Other body",
            null,
            null,
            DateTimeOffset.UtcNow);

        await repository.AddAsync(matching, CancellationToken.None);
        await repository.AddAsync(email, CancellationToken.None);
        await repository.AddAsync(other, CancellationToken.None);
        await database.Context.SaveChangesAsync(CancellationToken.None);

        var specification = new NotificationsByUserSpecification("user-123", pageNumber: 1, pageSize: 20);

        var results = await repository.ListAsync(specification, CancellationToken.None);

        var notification = Assert.Single(results);
        Assert.Equal(matching.Id, notification.Id);
        Assert.Equal(NotificationChannel.InApp, notification.Channel);
    }

    /// <summary>
    /// The two set-based paths write what <see cref="Notification.MarkAsRead"/> writes. After the mark-read
    /// command became a conditional update, "read" has a definition in the domain and a second one in SQL;
    /// this is what stops them drifting.
    /// </summary>
    [Fact]
    public async Task MarkReadAsync_and_MarkAllReadAsync_write_what_MarkAsRead_writes()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationRepository(database.Context);
        var now = new DateTimeOffset(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);

        Notification InApp(string userId) => Notification.Queue(
            NotificationChannel.InApp,
            NotificationRecipient.Create(userId, "user@example.com", null),
            "Subject",
            "Body",
            null,
            null,
            now.AddMinutes(-5));

        var single = InApp("user-123");
        var bulk = InApp("user-123");
        var theirs = InApp("user-456");

        // The reference: the domain method applied in memory to an identical row.
        var reference = InApp("user-123");
        reference.MarkAsRead(now);

        await repository.AddAsync(single, CancellationToken.None);
        await repository.AddAsync(bulk, CancellationToken.None);
        await repository.AddAsync(theirs, CancellationToken.None);
        await database.Context.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(1, await repository.MarkReadAsync(single.Id, "user-123", now, CancellationToken.None));
        Assert.Equal(1, await repository.MarkAllReadAsync("user-123", now, CancellationToken.None));

        database.Context.ChangeTracker.Clear();
        var rows = await database.Context.Notifications.AsNoTracking().ToListAsync();

        foreach (var updated in rows.Where(r => r.Recipient.UserId == "user-123"))
        {
            Assert.Equal(reference.ReadAt, updated.ReadAt);
            Assert.Equal(reference.LastUpdatedUtc, updated.LastUpdatedUtc);
        }

        // Somebody else's row is untouched by either path — ownership lives in both predicates.
        var untouched = Assert.Single(rows, r => r.Recipient.UserId == "user-456");
        Assert.Null(untouched.ReadAt);
    }

    /// <summary>Zero rows is the idempotent case as much as the refused one, which is why the handler reads the
    /// row to tell them apart rather than treating zero as a failure.</summary>
    [Fact]
    public async Task MarkReadAsync_affects_nothing_when_already_read_or_not_the_callers()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationRepository(database.Context);
        var now = new DateTimeOffset(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);

        var mine = Notification.Queue(
            NotificationChannel.InApp,
            NotificationRecipient.Create("user-123", "user@example.com", null),
            "Subject",
            "Body",
            null,
            null,
            now.AddMinutes(-5));

        await repository.AddAsync(mine, CancellationToken.None);
        await database.Context.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(1, await repository.MarkReadAsync(mine.Id, "user-123", now, CancellationToken.None));

        // Already read: no rows, and the first read time survives.
        Assert.Equal(0, await repository.MarkReadAsync(
            mine.Id, "user-123", now.AddHours(1), CancellationToken.None));

        // Not the caller's: no rows.
        Assert.Equal(0, await repository.MarkReadAsync(mine.Id, "user-456", now, CancellationToken.None));

        database.Context.ChangeTracker.Clear();
        var stored = Assert.Single(await database.Context.Notifications.AsNoTracking().ToListAsync());
        Assert.Equal(now, stored.ReadAt);
    }
}


