using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;

namespace Talim.Erp.Notifications.Domain.Specifications;

/// <summary>
/// One page of a user's inbox, newest first.
///
/// <para>
/// <strong>In-app only.</strong> A notification may be produced on more than one channel for a single act —
/// the same copy sent as an in-app message and as an email — and only the in-app one is the user's copy. An
/// email row is a record that an email was sent, not a message sitting in someone's inbox, so without this
/// filter one act would appear twice and be counted unread twice. This module makes the omission worse than
/// duplication: <c>NotificationDispatcher</c> <c>Cancel</c>s the row of a channel the recipient opted out of,
/// so an unfiltered inbox would show a user rows for things deliberately not sent to them.
/// </para>
///
/// <para>
/// <strong>Cancelled is excluded; every other status is not.</strong> The distinction is what the status means
/// to the recipient rather than to the dispatcher. A <c>Pending</c> row is a notification they were sent that
/// has not been pushed <em>yet</em> — within the poll interval the inbox is simply ahead of the push, which is
/// correct. A <c>Failed</c> one is a notification they were meant to receive and did not, and the inbox is
/// where they still can. Only <c>Cancelled</c> means the system decided not to send it, and a record of
/// something deliberately withheld is not the user's mail.
/// </para>
/// </summary>
public sealed class NotificationsByUserSpecification : Specification<Notification>
{
    /// <param name="userId">The recipient — always the authenticated caller. A userless notification carries an
    /// empty recipient id and so matches nobody, which is the intent.</param>
    /// <param name="pageNumber">1-based.</param>
    /// <param name="pageSize">Bounded by the query's validator, not here.</param>
    /// <param name="unreadOnly">Restrict to notifications the user has not opened.</param>
    public NotificationsByUserSpecification(
        string userId, int pageNumber, int pageSize, bool unreadOnly = false)
    {
        Query.Where(notification =>
            notification.Recipient.UserId == userId &&
            notification.Channel == NotificationChannel.InApp &&
            notification.Status != NotificationStatus.Cancelled);

        if (unreadOnly)
        {
            Query.Where(notification => notification.ReadAt == null);
        }

        // The ordering ends on Id because it must not be able to tie. Two notifications created in the same
        // instant have no defined relative order otherwise, so offset paging can return one of them on two
        // pages and another on none — and the missing one is indistinguishable from a row that does not exist.
        // DueNotificationsSpecification carries the same tiebreak for the same reason.
        Query.OrderByDescending(notification => notification.CreatedUtc)
             .ThenBy(notification => notification.Id)
             .Skip((pageNumber - 1) * pageSize)
             .Take(pageSize);
    }
}
