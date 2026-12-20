using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Notifications.Domain.Events;

public sealed class NotificationQueuedDomainEvent : DomainEventBase
{
    public NotificationQueuedDomainEvent(
        Guid notificationId,
        string recipientUserId,
        string channelName,
        DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        NotificationId = notificationId;
        RecipientUserId = recipientUserId;
        ChannelName = channelName;
    }

    public Guid NotificationId { get; }
    public string RecipientUserId { get; }
    public string ChannelName { get; }
}
