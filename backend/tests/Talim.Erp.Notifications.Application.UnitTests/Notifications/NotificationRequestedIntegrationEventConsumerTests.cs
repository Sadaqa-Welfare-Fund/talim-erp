using Ardalis.Result;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;
using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.Notifications.Infrastructure.Messaging.Consumers;
using Talim.Erp.SharedKernel.Messaging;
using Mediator;
using Microsoft.Extensions.Logging;
using DomainChannel = Talim.Erp.Notifications.Domain.Enums.NotificationChannel;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

/// <summary>
/// Pins the consumer's classification contract: which failures are dropped as permanent
/// (retrying cannot change the outcome) and which are surfaced as transient so the
/// gateway's Wolverine retry policy takes over. The consumer had no tests when the
/// service-location defect shipped; these document the pure logic independently of wiring.
/// </summary>
public class NotificationRequestedIntegrationEventConsumerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ILogger<NotificationRequestedIntegrationEvent>> _logger = new();

    private static NotificationRequestedIntegrationEvent CreateEvent(
        NotificationChannel channel = NotificationChannel.InApp) => new(
        EventId: Guid.NewGuid(),
        SourceModule: "Srm",
        RecipientUserId: "0d4f2c69-58a1-4ae0-9df1-2f1f7f2f0a11",
        RecipientEmail: "person@example.com",
        RecipientPhoneNumber: "+5511999999999",
        Channel: channel,
        Subject: "A task was assigned to you",
        Body: "You have been assigned the task \"Review partner\".",
        TemplateKey: "srm.task-assigned",
        ScheduledSendUtc: new DateTimeOffset(2026, 8, 6, 12, 0, 0, TimeSpan.Zero),
        CorrelationId: "task-42",
        Metadata: new Dictionary<string, string> { ["EntityType"] = "Task", ["EntityId"] = "42" });

    private void SetupSend(Result<Guid> result, Action<QueueNotificationCommand>? capture = null)
        => _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<Guid>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<Guid>>, CancellationToken>((request, _) => capture?.Invoke((QueueNotificationCommand)request))
            .ReturnsAsync(result);

    private Task Handle(NotificationRequestedIntegrationEvent message)
        => NotificationRequestedIntegrationEventConsumer.HandleAsync(message, _mediator.Object, _logger.Object, CancellationToken.None);

    private void VerifyErrorLogged(Times times)
        => _logger.Verify(
            logger => logger.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => true),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);

    [Fact]
    public async Task HandleAsync_Success_SendsCommandCarryingEveryEventField()
    {
        var message = CreateEvent();
        QueueNotificationCommand? captured = null;
        SetupSend(Result.Success(Guid.NewGuid()), command => captured = command);

        await Handle(message);

        _mediator.Verify(m => m.Send(It.IsAny<IRequest<Result<Guid>>>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(captured);
        Assert.Equal(message.RecipientUserId, captured.RecipientUserId);
        Assert.Equal(message.RecipientEmail, captured.RecipientEmail);
        Assert.Equal(message.RecipientPhoneNumber, captured.RecipientPhoneNumber);
        Assert.Equal(DomainChannel.InApp, captured.Channel);
        Assert.Equal(message.Subject, captured.Subject);
        Assert.Equal(message.Body, captured.Body);
        Assert.Equal(message.TemplateKey, captured.TemplateKey);
        Assert.Same(message.Metadata, captured.Metadata);
        Assert.Equal(message.ScheduledSendUtc, captured.ScheduledSendUtc);
        Assert.Equal(message.CorrelationId, captured.CorrelationId);
    }

    [Theory]
    [InlineData(NotificationChannel.Email, nameof(DomainChannel.Email))]
    [InlineData(NotificationChannel.Sms, nameof(DomainChannel.Sms))]
    [InlineData(NotificationChannel.InApp, nameof(DomainChannel.InApp))]
    public async Task HandleAsync_MapsEveryWireChannelToItsDomainChannel(NotificationChannel wireChannel, string expectedDomainName)
    {
        QueueNotificationCommand? captured = null;
        SetupSend(Result.Success(Guid.NewGuid()), command => captured = command);

        await Handle(CreateEvent(wireChannel));

        Assert.NotNull(captured);
        Assert.Equal(expectedDomainName, captured.Channel.Name);
    }

    [Fact]
    public async Task HandleAsync_UnknownChannel_DropsWithoutSendingAndLogsError()
    {
        var message = CreateEvent((NotificationChannel)99);

        await Handle(message);

        _mediator.Verify(m => m.Send(It.IsAny<IRequest<Result<Guid>>>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyErrorLogged(Times.Once());
    }

    [Theory]
    [InlineData(ResultStatus.Invalid)]
    [InlineData(ResultStatus.NotFound)]
    [InlineData(ResultStatus.Forbidden)]
    [InlineData(ResultStatus.Unauthorized)]
    public async Task HandleAsync_PermanentFailure_DoesNotThrowAndLogsError(ResultStatus status)
    {
        SetupSend(status switch
        {
            ResultStatus.Invalid => Result<Guid>.Invalid(new ValidationError("RecipientEmail", "required")),
            ResultStatus.NotFound => Result<Guid>.NotFound("no such recipient"),
            ResultStatus.Forbidden => Result<Guid>.Forbidden("not allowed"),
            _ => Result<Guid>.Unauthorized("no identity"),
        });

        await Handle(CreateEvent());

        _mediator.Verify(m => m.Send(It.IsAny<IRequest<Result<Guid>>>(), It.IsAny<CancellationToken>()), Times.Once);
        VerifyErrorLogged(Times.Once());
    }

    [Fact]
    public async Task HandleAsync_TransientFailure_ThrowsTransientMessagingException()
    {
        SetupSend(Result<Guid>.Error("database unavailable"));

        await Assert.ThrowsAsync<TransientMessagingException>(() => Handle(CreateEvent()));
    }
}
