using Ardalis.Result;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Behaviors;
using Mediator;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;

/// <summary>
/// Command that encapsulates all data required to persist a notification for delivery.
/// </summary>
public sealed record QueueNotificationCommand(
    string RecipientUserId,
    string? RecipientEmail,
    string? RecipientPhoneNumber,
    NotificationChannel Channel,
    string Subject,
    string Body,
    string? TemplateKey,
    IReadOnlyDictionary<string, string>? Metadata,
    DateTimeOffset? ScheduledSendUtc,
    string? CorrelationId) : IRequest<Result<Guid>>, ITransactional;


