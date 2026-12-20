using Ardalis.Result;
using Talim.Erp.Notifications.Domain.Aggregates;

namespace Talim.Erp.Notifications.Application.Contracts.Services;

public interface INotificationContentBuilder
{
    Task<Result<NotificationContent>> BuildAsync(Notification notification, CancellationToken cancellationToken = default);
}

public sealed record NotificationContent(string Subject, string Body, bool IsHtml);


