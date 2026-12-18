using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.Identity;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

public class QueueNotificationCommandHandlerTests
{
    private readonly Mock<INotificationRepository> _repositoryMock = new();
    private readonly Mock<IUserEmailDirectory> _emailDirectoryMock = new();
    private readonly QueueNotificationCommandHandler _handler;

    public QueueNotificationCommandHandlerTests()
    {
        _repositoryMock
            .Setup(repository => repository.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Notification notification, CancellationToken _) => notification);

        _handler = new QueueNotificationCommandHandler(
            _repositoryMock.Object,
            _emailDirectoryMock.Object,
            TimeProvider.System,
            new Mock<ILogger<QueueNotificationCommandHandler>>().Object);
    }

    private static QueueNotificationCommand Command(
        string recipientUserId = "user-123",
        string? recipientEmail = "user@example.com",
        NotificationChannel? channel = null) => new(
        recipientUserId,
        recipientEmail,
        RecipientPhoneNumber: null,
        channel ?? NotificationChannel.Email,
        "Subject",
        "Body",
        TemplateKey: null,
        Metadata: new Dictionary<string, string> { ["key"] = "value" },
        ScheduledSendUtc: DateTimeOffset.UtcNow.AddMinutes(5),
        CorrelationId: "corr-1");

    [Fact]
    public async Task Handle_ReturnsSuccess_WhenNotificationQueued()
    {
        var command = Command();

        var result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotEqual(Guid.Empty, result.Value);

        _repositoryMock.Verify(
            repository => repository.AddAsync(
                It.Is<Notification>(n =>
                    n.Recipient.UserId == command.RecipientUserId &&
                    n.Subject == command.Subject &&
                    n.Body == command.Body &&
                    n.CorrelationId == command.CorrelationId),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>An explicitly supplied address is honored as-is — no lookup, no verification. The directory
    /// exists for recipients addressed only by user id.</summary>
    [Fact]
    public async Task Handle_AnExplicitAddress_BypassesTheDirectory()
    {
        await _handler.Handle(Command(recipientEmail: "user@example.com"), CancellationToken.None);

        _emailDirectoryMock.Verify(
            directory => directory.GetEmailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_ResolvesTheAddress_WhenEmailChannelCarriesOnlyAUserId()
    {
        var localUserId = Guid.NewGuid();
        _emailDirectoryMock
            .Setup(directory => directory.GetEmailAsync(localUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("resolved@example.com");

        var result = await _handler.Handle(
            Command(recipientUserId: localUserId.ToString(), recipientEmail: null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotEqual(Guid.Empty, result.Value);
        _repositoryMock.Verify(
            repository => repository.AddAsync(
                It.Is<Notification>(n => n.Recipient.Email == "resolved@example.com"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>The skip is a SUCCESS carrying the empty sentinel: no row is created, so there is nothing to
    /// dispatch or retry, and the integration-event consumer acks instead of dead-lettering — retrying cannot
    /// conjure an address.</summary>
    [Fact]
    public async Task Handle_SkipsAsASuccess_WhenTheUserHasNoEmailOnRecord()
    {
        var localUserId = Guid.NewGuid();
        _emailDirectoryMock
            .Setup(directory => directory.GetEmailAsync(localUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        var result = await _handler.Handle(
            Command(recipientUserId: localUserId.ToString(), recipientEmail: null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(Guid.Empty, result.Value);
        _repositoryMock.Verify(
            repository => repository.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_NeverLooksUp_ForTheInAppChannel()
    {
        var result = await _handler.Handle(
            Command(recipientUserId: Guid.NewGuid().ToString(), recipientEmail: null, channel: NotificationChannel.InApp),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _emailDirectoryMock.Verify(
            directory => directory.GetEmailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>
    /// A non-Guid user id cannot reach the directory — the lookup is keyed by the canonical local Guid, and
    /// format-guessing is the recorded bug the in-app channel's doc warns about. The request falls through to
    /// the aggregate's channel-identifier guard: an Email notification without an address is refused as a
    /// domain rule violation (400 / permanent on the consumer path), exactly as before this handler learned to
    /// resolve. ValidationBehavior normally rejects this earlier; the throw is the defence in depth.
    /// </summary>
    [Fact]
    public async Task Handle_ANonGuidUserId_IsRefusedRatherThanLookedUpOrSkipped()
    {
        var command = Command(recipientUserId: "user-123", recipientEmail: null);

        await Assert.ThrowsAsync<DomainValidationException>(
            () => _handler.Handle(command, CancellationToken.None).AsTask());

        _emailDirectoryMock.Verify(
            directory => directory.GetEmailAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _repositoryMock.Verify(
            repository => repository.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
