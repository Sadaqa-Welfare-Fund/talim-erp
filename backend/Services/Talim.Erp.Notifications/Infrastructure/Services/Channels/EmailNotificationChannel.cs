using Ardalis.GuardClauses;
using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Services;
using Talim.Erp.Notifications.Application.Contracts.Services.Channels;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;

namespace Talim.Erp.Notifications.Infrastructure.Services.Channels;

/// <summary>
/// Notification channel that sends email via the configured <see cref="IEmailSender"/>.
/// </summary>
public sealed class EmailNotificationChannel(IEmailSender emailSender) : INotificationChannel
{
    private readonly IEmailSender _emailSender = emailSender;

    /// <inheritdoc />
    public NotificationChannel Channel => NotificationChannel.Email;

    /// <inheritdoc />
    public async Task<Result> SendAsync(Notification notification, NotificationContent content, CancellationToken cancellationToken = default)
    {
        Guard.Against.Null(notification);
        Guard.Against.Null(notification.Recipient, nameof(notification.Recipient));
        Guard.Against.NullOrWhiteSpace(notification.Recipient.Email, nameof(notification.Recipient.Email));

        var message = new EmailMessage(
            notification.Recipient.Email,
            content.Subject,
            content.Body,
            content.IsHtml,
            CorrelationId: notification.CorrelationId);

        await _emailSender.SendEmailAsync(message, cancellationToken);

        return Result.Success();
    }
}


