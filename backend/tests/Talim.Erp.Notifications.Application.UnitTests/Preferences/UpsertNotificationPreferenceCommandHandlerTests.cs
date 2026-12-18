using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.Features.Preferences.Commands.UpsertNotificationPreference;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.UnitTests.Preferences;

/// <summary>
/// Setting a channel preference. These tests changed shape with the command: it used to take a user id, which
/// let a client set anybody's preference — and silencing another user's notifications is a worse outcome than
/// reading their mail, because nothing about the system looks wrong afterwards.
/// </summary>
public class UpsertNotificationPreferenceCommandHandlerTests
{
    private static readonly Guid Caller = new("22222222-2222-2222-2222-222222222222");

    private readonly Mock<INotificationPreferenceRepository> _repositoryMock = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();
    private readonly UpsertNotificationPreferenceCommandHandler _handler;

    public UpsertNotificationPreferenceCommandHandlerTests()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns(Caller);

        _repositoryMock
            .Setup(repository => repository.AddAsync(It.IsAny<NotificationPreference>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((NotificationPreference preference, CancellationToken _) => preference);
        _repositoryMock
            .Setup(repository => repository.UpdateAsync(It.IsAny<NotificationPreference>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(1));

        _handler = new UpsertNotificationPreferenceCommandHandler(
            _repositoryMock.Object, _currentUser.Object, TimeProvider.System);
    }

    [Fact]
    public async Task Handle_AddsPreference_WhenNoneExists()
    {
        _repositoryMock
            .Setup(repository => repository.GetByUserAndChannelAsync(It.IsAny<Guid>(), It.IsAny<NotificationChannel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((NotificationPreference?)null);

        var command = new UpsertNotificationPreferenceCommand(NotificationChannel.Email, true);

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repositoryMock.Verify(
            repository => repository.AddAsync(
                It.Is<NotificationPreference>(preference =>
                    // The recorded preference is the caller's — the assertion that the removed parameter used
                    // to make impossible to state.
                    preference.UserId == Caller &&
                    preference.Channel == command.Channel &&
                    preference.IsEnabled == command.IsEnabled),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _repositoryMock.Verify(
            repository => repository.UpdateAsync(It.IsAny<NotificationPreference>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_UpdatesPreference_WhenExisting()
    {
        var existing = NotificationPreference.Create(Caller, NotificationChannel.Email, true, DateTimeOffset.UtcNow);
        _repositoryMock
            .Setup(repository => repository.GetByUserAndChannelAsync(existing.UserId, existing.Channel, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var command = new UpsertNotificationPreferenceCommand(existing.Channel, false);

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.False(existing.IsEnabled);
        _repositoryMock.Verify(
            repository => repository.UpdateAsync(existing, It.IsAny<CancellationToken>()),
            Times.Once);
        _repositoryMock.Verify(
            repository => repository.AddAsync(It.IsAny<NotificationPreference>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>The preference is looked up for the caller, so the lookup itself carries the caller's id. If it
    /// ever took something else, the "existing" branch would update somebody else's row.</summary>
    [Fact]
    public async Task Handle_LooksUpTheCallersPreference()
    {
        _repositoryMock
            .Setup(repository => repository.GetByUserAndChannelAsync(It.IsAny<Guid>(), It.IsAny<NotificationChannel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((NotificationPreference?)null);

        await _handler.Handle(
            new UpsertNotificationPreferenceCommand(NotificationChannel.InApp, false), CancellationToken.None);

        _repositoryMock.Verify(
            repository => repository.GetByUserAndChannelAsync(
                Caller, NotificationChannel.InApp, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Unlike the reads, an unmirrored caller cannot be answered with an empty result — there is no local user
    /// to record the preference against. Reporting success and storing nothing would be a lie the user only
    /// discovers when the notifications keep arriving.
    /// </summary>
    [Fact]
    public async Task Handle_IsNotFound_AndWritesNothing_ForAnUnmirroredCaller()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns((Guid?)null);

        var result = await _handler.Handle(
            new UpsertNotificationPreferenceCommand(NotificationChannel.Email, false), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        _repositoryMock.Verify(
            repository => repository.AddAsync(It.IsAny<NotificationPreference>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _repositoryMock.Verify(
            repository => repository.UpdateAsync(It.IsAny<NotificationPreference>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_PropagatesException_WhenRepositoryThrows()
    {
        // The handler no longer swallows exceptions into a client-facing Result.Error — that leaked raw
        // exception text and turned transient DB faults into permanent 400s. Faults must propagate so the
        // pipeline behaviors classify them (consistent with QueueNotificationCommandHandler).
        _repositoryMock
            .Setup(repository => repository.GetByUserAndChannelAsync(It.IsAny<Guid>(), It.IsAny<NotificationChannel>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database down"));

        var command = new UpsertNotificationPreferenceCommand(NotificationChannel.Email, true);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.Handle(command, CancellationToken.None).AsTask());
    }
}
