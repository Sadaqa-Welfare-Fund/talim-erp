using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;

namespace Talim.Erp.Notifications.Domain.Specifications;

/// <summary>
/// The user's unread inbox, criteria-only — no ordering and no paging, because its callers count rows or
/// update them in place rather than displaying them.
///
/// <para>
/// The recipient, channel and cancelled rules are deliberately identical to
/// <see cref="NotificationsByUserSpecification"/>. A count that disagreed with the list it labels would be
/// worse than no count: a badge showing three over a page showing two sends the user looking for a message
/// that is not there. The duplication between the two classes is the price of that agreement, and the tests
/// assert they agree rather than trusting the reader to notice.
/// </para>
/// </summary>
public sealed class UnreadNotificationsByUserSpecification : Specification<Notification>
{
    public UnreadNotificationsByUserSpecification(string userId)
    {
        Query.Where(notification =>
            notification.Recipient.UserId == userId &&
            notification.Channel == NotificationChannel.InApp &&
            notification.Status != NotificationStatus.Cancelled &&
            notification.ReadAt == null);
    }
}
