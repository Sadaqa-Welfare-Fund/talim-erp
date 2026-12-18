using System.Text.Json;
using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Identity;
using Mediator;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;

/// <summary>
/// Handles requests to queue notifications for asynchronous processing. For the Email channel, a recipient
/// addressed only by user id has the address resolved here, at queue time — publishers only know user ids,
/// and resolving before <see cref="Notification.Queue"/> is what keeps the aggregate's channel-identifier
/// guard intact: an Email row without an address remains unrepresentable, not merely unvalidated.
/// </summary>
public sealed class QueueNotificationCommandHandler(
    INotificationRepository notificationRepository,
    IUserEmailDirectory userEmailDirectory,
    TimeProvider timeProvider,
    ILogger<QueueNotificationCommandHandler> logger)
    : IRequestHandler<QueueNotificationCommand, Result<Guid>>
{
    private readonly INotificationRepository _notificationRepository = notificationRepository;
    private readonly IUserEmailDirectory _userEmailDirectory = userEmailDirectory;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<QueueNotificationCommandHandler> _logger = logger;

    /// <inheritdoc />
    public async ValueTask<Result<Guid>> Handle(QueueNotificationCommand request, CancellationToken cancellationToken)
    {
        // No blanket try/catch: invalid input is thrown by ValidationBehavior and mapped to Result.Invalid by
        // DomainExceptionBehavior (QueueNotificationCommandValidator mirrors the domain guards). If either
        // behavior is removed/reordered this safety net breaks. Genuine infrastructure faults
        // must propagate so the integration-event consumer can classify them as transient and retry —
        // swallowing everything into Result.Error both leaked internal messages and mislabelled permanent
        // failures as retryable.
        var email = request.RecipientEmail;

        // Publishers only know user IDs; resolve the address here so the email channel never has to. An
        // explicitly supplied address is honored without a lookup; a non-Guid user id falls through and is
        // refused by the guards below. Unresolvable address = skip as a SUCCESS (empty sentinel, no row): the
        // consumer must ack — retrying cannot conjure an address — and when the InApp+Email pair lands, the
        // in-app twin published alongside still reaches the user.
        if (request.Channel == NotificationChannel.Email
            && string.IsNullOrWhiteSpace(email)
            && Guid.TryParse(request.RecipientUserId, out var localUserId))
        {
            email = await _userEmailDirectory.GetEmailAsync(localUserId, cancellationToken);

            if (string.IsNullOrWhiteSpace(email))
            {
                _logger.LogWarning(
                    "NotificationEmailSkipped: recipient={RecipientUserId} subject={Subject} reason={Reason}",
                    request.RecipientUserId,
                    request.Subject,
                    "no email on record for user");
                return Result.Success(Guid.Empty);
            }
        }

        var recipient = NotificationRecipient.Create(
            request.RecipientUserId,
            email,
            request.RecipientPhoneNumber);

        var metadataJson = request.Metadata is null
            ? null
            : JsonSerializer.Serialize(request.Metadata);

        var notification = Notification.Queue(
            request.Channel,
            recipient,
            request.Subject,
            request.Body,
            request.TemplateKey,
            metadataJson,
            _timeProvider.GetUtcNow(),
            request.ScheduledSendUtc,
            request.CorrelationId);

        await _notificationRepository.AddAsync(notification, cancellationToken);

        return Result.Success(notification.Id);
    }
}
