using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.Specifications;
using Talim.Erp.Notifications.Domain.ValueObjects;

namespace Talim.Erp.Notifications.Domain.UnitTests.Notifications;

/// <summary>
/// What a user's inbox shows, and what it deliberately does not.
///
/// <para>
/// Evaluated in memory through the specification evaluator rather than against a database. That proves the
/// predicate and the ordering, which is what these rules are; it does not prove the SQL, which the
/// infrastructure tests cover.
/// </para>
/// </summary>
public class NotificationsByUserSpecificationTests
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
            // An email is supplied because the recipient value object requires a contact method on every
            // channel — see NotificationRecipient.Create. These tests take that as given; whether the rule
            // should apply to in-app at all is argued elsewhere.
            NotificationRecipient.Create(userId, "user@example.com", null),
            "Subject",
            "Body",
            null,
            null,
            createdUtc ?? Now);

    private static List<Notification> Evaluate(
        IEnumerable<Notification> rows, Specification<Notification> specification) =>
        [.. specification.Evaluate(rows)];

    private static NotificationsByUserSpecification Page(
        int pageNumber = 1, int pageSize = 20, bool unreadOnly = false) =>
        new(Me, pageNumber, pageSize, unreadOnly);

    [Fact]
    public void Another_users_notifications_are_excluded()
    {
        var mine = Queue(Me);
        var theirs = Queue(SomebodyElse);

        var page = Evaluate([mine, theirs], Page());

        Assert.Equal(mine.Id, Assert.Single(page).Id);
    }

    /// <summary>The rule the whole specification exists for: an email row is a record that an email was sent,
    /// not a message in an inbox. Without it a single act published on two channels appears twice.</summary>
    [Fact]
    public void An_email_notification_is_excluded()
    {
        var inApp = Queue(Me);
        var email = Queue(Me, NotificationChannel.Email);

        var page = Evaluate([inApp, email], Page());

        Assert.Equal(inApp.Id, Assert.Single(page).Id);
    }

    /// <summary>A cancelled row is one the system decided not to send — a record of something deliberately
    /// withheld, which is not the user's mail. It is the only status excluded.</summary>
    [Fact]
    public void A_cancelled_notification_is_excluded()
    {
        var live = Queue(Me);
        var cancelled = Queue(Me);
        cancelled.Cancel(Now, "User has opted out of this channel.");

        var page = Evaluate([live, cancelled], Page());

        Assert.Equal(live.Id, Assert.Single(page).Id);
    }

    /// <summary>Within the dispatcher's poll interval the inbox is simply ahead of the push. Hiding pending
    /// rows would make a notification invisible for the ten seconds after it was raised.</summary>
    [Fact]
    public void A_pending_notification_is_included()
    {
        var pending = Queue(Me);

        var page = Evaluate([pending], Page());

        Assert.Equal(NotificationStatus.Pending, Assert.Single(page).Status);
    }

    /// <summary>A failed delivery is a notification the user was meant to receive and did not. The inbox is
    /// where they still can.</summary>
    [Fact]
    public void A_failed_notification_is_included()
    {
        var failed = Queue(Me);

        // Drive it to the terminal state rather than asserting against the attempt budget: the budget is
        // internal to the aggregate, and this test cares that a Failed row is visible, not how many tries it
        // took to get there.
        while (failed.Status != NotificationStatus.Failed)
        {
            failed.RecordAttempt(Now);
            failed.HandleFailure("channel unavailable", Now);
        }

        Assert.Single(Evaluate([failed], Page()));
    }

    [Fact]
    public void Unread_only_excludes_what_has_been_read()
    {
        var unread = Queue(Me);
        var read = Queue(Me);
        read.MarkAsRead(Now);

        var page = Evaluate([unread, read], Page(unreadOnly: true));

        Assert.Equal(unread.Id, Assert.Single(page).Id);
    }

    [Fact]
    public void Without_the_filter_read_and_unread_both_appear()
    {
        var unread = Queue(Me);
        var read = Queue(Me);
        read.MarkAsRead(Now);

        Assert.Equal(2, Evaluate([unread, read], Page()).Count);
    }

    [Fact]
    public void Rows_are_newest_first()
    {
        var older = Queue(Me, createdUtc: Now.AddMinutes(-10));
        var newer = Queue(Me, createdUtc: Now);

        var page = Evaluate([older, newer], Page());

        Assert.Equal(newer.Id, page[0].Id);
        Assert.Equal(older.Id, page[1].Id);
    }

    /// <summary>
    /// The reason the ordering ends on Id. Rows sharing a creation instant have no defined relative order
    /// otherwise, so paging can return one of them on two pages and another on none — and the missing one is
    /// indistinguishable from a row that does not exist. Every row must appear exactly once across the pages.
    /// </summary>
    [Fact]
    public void Rows_sharing_a_timestamp_page_deterministically()
    {
        var rows = Enumerable.Range(0, 6).Select(_ => Queue(Me, createdUtc: Now)).ToList();

        var first = Evaluate(rows, Page(pageNumber: 1, pageSize: 2));
        var second = Evaluate(rows, Page(pageNumber: 2, pageSize: 2));
        var third = Evaluate(rows, Page(pageNumber: 3, pageSize: 2));

        var seen = first.Concat(second).Concat(third).Select(n => n.Id).ToList();

        Assert.Equal(6, seen.Count);
        Assert.Equal(6, seen.Distinct().Count());
        Assert.Equal(rows.Select(r => r.Id).OrderBy(id => id), seen.OrderBy(id => id));
    }

    [Fact]
    public void A_page_is_bounded_by_its_size()
    {
        var rows = Enumerable.Range(0, 5).Select(i => Queue(Me, createdUtc: Now.AddMinutes(-i))).ToList();

        Assert.Equal(2, Evaluate(rows, Page(pageSize: 2)).Count);
    }
}
