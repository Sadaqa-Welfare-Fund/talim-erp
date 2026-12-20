using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.Specifications;
using Talim.Erp.Notifications.Domain.ValueObjects;

namespace Talim.Erp.Notifications.Domain.UnitTests.Notifications;

/// <summary>
/// The unread count, and — the point of this file — that it cannot disagree with the list it labels.
///
/// <para>
/// The two specifications repeat their recipient, channel and cancelled rules rather than sharing them. That
/// duplication is deliberate (one pages and orders, the other does neither), and duplication drifts. A badge
/// showing three over a page showing two sends a user looking for a message that is not there, so the
/// agreement is asserted here rather than left to whoever edits one of the two files next.
/// </para>
/// </summary>
public class UnreadNotificationsByUserSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);
    private const string Me = "11111111-1111-1111-1111-111111111111";
    private const string SomebodyElse = "22222222-2222-2222-2222-222222222222";

    private static Notification Queue(
        string userId,
        NotificationChannel? channel = null,
        DateTimeOffset? createdUtc = null) =>
        Notification.Queue(
            channel ?? NotificationChannel.InApp,
            NotificationRecipient.Create(userId, "user@example.com", null),
            "Subject",
            "Body",
            null,
            null,
            createdUtc ?? Now);

    private static List<Notification> Evaluate(
        IEnumerable<Notification> rows, Specification<Notification> specification) =>
        [.. specification.Evaluate(rows)];

    [Fact]
    public void Counts_only_the_callers_unread_in_app_notifications()
    {
        var mineUnread = Queue(Me);
        var mineRead = Queue(Me);
        mineRead.MarkAsRead(Now);
        var mineEmail = Queue(Me, NotificationChannel.Email);
        var theirs = Queue(SomebodyElse);

        var unread = Evaluate(
            [mineUnread, mineRead, mineEmail, theirs], new UnreadNotificationsByUserSpecification(Me));

        Assert.Equal(mineUnread.Id, Assert.Single(unread).Id);
    }

    [Fact]
    public void A_cancelled_notification_is_not_counted()
    {
        var cancelled = Queue(Me);
        cancelled.Cancel(Now, "User has opted out of this channel.");

        Assert.Empty(Evaluate([cancelled], new UnreadNotificationsByUserSpecification(Me)));
    }

    [Fact]
    public void An_empty_inbox_counts_zero()
    {
        Assert.Empty(Evaluate([], new UnreadNotificationsByUserSpecification(Me)));
    }

    /// <summary>
    /// The agreement test. Over a mixed set, the unread specification must select exactly the rows the paged
    /// specification selects when asked for unread only. If someone adds a rule to one and not the other, this
    /// is what says so.
    /// </summary>
    [Fact]
    public void The_count_selects_exactly_what_the_unread_page_selects()
    {
        var cancelled = Queue(Me);
        cancelled.Cancel(Now, "opted out");
        var read = Queue(Me);
        read.MarkAsRead(Now);

        List<Notification> rows =
        [
            Queue(Me, createdUtc: Now),
            Queue(Me, createdUtc: Now.AddMinutes(-1)),
            read,
            cancelled,
            Queue(Me, NotificationChannel.Email),
            Queue(SomebodyElse),
        ];

        var counted = Evaluate(rows, new UnreadNotificationsByUserSpecification(Me))
            .Select(n => n.Id)
            .OrderBy(id => id);

        var paged = Evaluate(rows, new NotificationsByUserSpecification(Me, 1, 100, unreadOnly: true))
            .Select(n => n.Id)
            .OrderBy(id => id);

        Assert.Equal(paged, counted);
    }
}
