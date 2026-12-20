using Talim.Erp.Notifications.Application.DTOs;
using Talim.Erp.Notifications.Domain.Aggregates;

namespace Talim.Erp.Notifications.Application.Mappers;

public static class NotificationMapper
{
    /// <summary>The one metadata key every client needs on every row. Lifted into a field of its own rather
    /// than left in the dictionary, so no client has to re-implement the lookup or guess at the casing.</summary>
    private const string ActionUrlKey = "ActionUrl";

    public static NotificationDto ToDto(Notification notification)
    {
        var metadata = notification.GetMetadata();

        return new NotificationDto(
            notification.Id,
            notification.Subject,
            notification.Body,
            notification.CreatedUtc,
            notification.ReadAt,
            metadata.TryGetValue(ActionUrlKey, out var actionUrl) && !string.IsNullOrWhiteSpace(actionUrl)
                ? actionUrl
                : null);
    }
}
