using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkAllNotificationsRead;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

public class MarkAllNotificationsReadCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Caller = Guid.NewGuid();

    private readonly Mock<INotificationRepository> _repository = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public MarkAllNotificationsReadCommandHandlerTests() =>
        _currentUser.SetupGet(c => c.LocalUserId).Returns(Caller);

    private MarkAllNotificationsReadCommandHandler Handler() =>
        new(_repository.Object, _currentUser.Object, new FakeTimeProvider(Now));

    [Fact]
    public async Task Clears_the_callers_inbox_in_one_statement()
    {
        _repository
            .Setup(r => r.MarkAllReadAsync(
                It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(12);

        var result = await Handler().Handle(new MarkAllNotificationsReadCommand(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repository.Verify(
            r => r.MarkAllReadAsync(Caller.ToString(), Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Nothing unread is not a failure. "Clear my inbox" on an empty inbox has succeeded, and
    /// reporting the row count would invite a caller to read zero as an error.</summary>
    [Fact]
    public async Task Succeeds_when_nothing_was_unread()
    {
        _repository
            .Setup(r => r.MarkAllReadAsync(
                It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var result = await Handler().Handle(new MarkAllNotificationsReadCommand(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
    }

    [Fact]
    public async Task An_unmirrored_caller_succeeds_and_writes_nothing()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns((Guid?)null);

        var result = await Handler().Handle(new MarkAllNotificationsReadCommand(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repository.Verify(
            r => r.MarkAllReadAsync(
                It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
