using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkNotificationRead;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

/// <summary>
/// Marking one notification read.
///
/// <para>
/// The happy path is one conditional statement, so these tests are mostly about the ambiguous one: the
/// statement reports how many rows it changed, and zero means three different things. Distinguishing them is
/// the handler's only real work.
/// </para>
/// </summary>
public class MarkNotificationReadCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Caller = Guid.NewGuid();
    private static readonly Guid SomebodyElse = Guid.NewGuid();

    private readonly Mock<INotificationRepository> _repository = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public MarkNotificationReadCommandHandlerTests() =>
        _currentUser.SetupGet(c => c.LocalUserId).Returns(Caller);

    private MarkNotificationReadCommandHandler Handler() =>
        new(_repository.Object, _currentUser.Object, new FakeTimeProvider(Now));

    private void SetupMarked(int rows) =>
        _repository
            .Setup(r => r.MarkReadAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);

    private void SetupLookup(Notification? notification) =>
        _repository
            .Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

    private static Notification Owned(Guid recipient)
    {
        var notification = Notification.Queue(
            NotificationChannel.InApp,
            NotificationRecipient.Create(recipient.ToString(), "user@example.com", null),
            "Subject",
            "Body",
            null,
            null,
            Now);
        notification.ClearDomainEvents();
        return notification;
    }

    [Fact]
    public async Task Marking_an_unread_notification_succeeds()
    {
        SetupMarked(1);

        var result = await Handler().Handle(new MarkNotificationReadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
    }

    /// <summary>The happy path costs one statement. Reading the row when the statement already succeeded would
    /// be a query per click for nothing.</summary>
    [Fact]
    public async Task The_happy_path_does_not_read_the_row()
    {
        SetupMarked(1);

        await Handler().Handle(new MarkNotificationReadCommand(Guid.NewGuid()), CancellationToken.None);

        _repository.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unknown_notification_is_not_found()
    {
        SetupMarked(0);
        SetupLookup(null);

        var result = await Handler().Handle(new MarkNotificationReadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Somebody_elses_notification_is_forbidden()
    {
        SetupMarked(0);
        SetupLookup(Owned(SomebodyElse));

        var result = await Handler().Handle(new MarkNotificationReadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    /// <summary>Zero rows because it was already read. Idempotent success — the `ReadAt is null` clause in the
    /// statement is what protected the original read time, and the caller is told the notification is read,
    /// which it is.</summary>
    [Fact]
    public async Task An_already_read_notification_succeeds_idempotently()
    {
        var alreadyRead = Owned(Caller);
        alreadyRead.MarkAsRead(Now.AddHours(-1));

        SetupMarked(0);
        SetupLookup(alreadyRead);

        var result = await Handler().Handle(new MarkNotificationReadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(Now.AddHours(-1), alreadyRead.ReadAt);
    }

    /// <summary>An authenticated caller the mirror has not seen owns nothing, so there is nothing to mark.
    /// NotFound rather than Forbidden: they learn only that it is not theirs to read, which is true.</summary>
    [Fact]
    public async Task An_unmirrored_caller_is_not_found_and_writes_nothing()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns((Guid?)null);

        var result = await Handler().Handle(new MarkNotificationReadCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        _repository.Verify(
            r => r.MarkReadAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>The caller's id reaches the statement untransformed — it is half of the predicate that makes
    /// the update safe, so it is worth pinning that the handler passes what it resolved.</summary>
    [Fact]
    public async Task The_callers_id_is_passed_to_the_statement()
    {
        SetupMarked(1);
        var id = Guid.NewGuid();

        await Handler().Handle(new MarkNotificationReadCommand(id), CancellationToken.None);

        _repository.Verify(
            r => r.MarkReadAsync(id, Caller.ToString(), Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Local, matching the SRM test projects: "is this due yet" and "when was this read" are decisions,
    /// and a decision that reads ambient time can only be tested by waiting for it.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
