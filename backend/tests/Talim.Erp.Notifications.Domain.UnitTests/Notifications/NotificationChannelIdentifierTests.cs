using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Exceptions;

namespace Talim.Erp.Notifications.Domain.UnitTests.Notifications;

/// <summary>
/// Each channel delivers by one identifier, and <c>Queue</c> is the only place in the domain holding both the
/// channel and the recipient. The value object cannot enforce this — it is built before anyone has said what
/// the notification is for.
/// </summary>
public class NotificationChannelIdentifierTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);

    private static Notification Queue(NotificationChannel channel, NotificationRecipient recipient) =>
        Notification.Queue(channel, recipient, "Subject", "Body", null, null, Now);

    private static NotificationRecipient UserOnly() =>
        NotificationRecipient.Create("11111111-1111-1111-1111-111111111111", null, null);

    private static NotificationRecipient EmailOnly() =>
        NotificationRecipient.Create(string.Empty, "user@example.com", null);

    private static NotificationRecipient PhoneOnly() =>
        NotificationRecipient.Create(string.Empty, null, "+13335557777");

    /// <summary>The case the whole change exists for. An in-app message is delivered to a SignalR connection
    /// and a connection belongs to a user id; the channel reads neither the address nor the number.</summary>
    [Fact]
    public void An_in_app_notification_needs_only_a_user_id()
    {
        var notification = Queue(NotificationChannel.InApp, UserOnly());

        Assert.Equal(NotificationChannel.InApp, notification.Channel);
        Assert.Null(notification.Recipient.Email);
    }

    [Fact]
    public void An_in_app_notification_without_a_user_id_is_refused()
    {
        var refusal = Assert.Throws<DomainValidationException>(
            () => Queue(NotificationChannel.InApp, EmailOnly()));

        Assert.Contains("user id", refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_email_notification_needs_an_address()
    {
        var refusal = Assert.Throws<DomainValidationException>(
            () => Queue(NotificationChannel.Email, UserOnly()));

        Assert.Contains("email address", refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_email_notification_with_an_address_is_queued()
    {
        var notification = Queue(NotificationChannel.Email, EmailOnly());

        Assert.Equal(NotificationChannel.Email, notification.Channel);
    }

    [Fact]
    public void An_sms_notification_needs_a_number()
    {
        var refusal = Assert.Throws<DomainValidationException>(
            () => Queue(NotificationChannel.Sms, UserOnly()));

        Assert.Contains("phone number", refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_sms_notification_with_a_number_is_queued()
    {
        var notification = Queue(NotificationChannel.Sms, PhoneOnly());

        Assert.Equal(NotificationChannel.Sms, notification.Channel);
    }

    /// <summary>An identifier a channel does not use is not an error — the twin-publish model, if it is ever
    /// adopted, sends the same recipient shape down two channels.</summary>
    [Fact]
    public void Extra_identifiers_are_accepted_and_unused()
    {
        var everything = NotificationRecipient.Create(
            "11111111-1111-1111-1111-111111111111", "user@example.com", "+13335557777");

        Assert.Equal(NotificationChannel.InApp, Queue(NotificationChannel.InApp, everything).Channel);
        Assert.Equal(NotificationChannel.Email, Queue(NotificationChannel.Email, everything).Channel);
        Assert.Equal(NotificationChannel.Sms, Queue(NotificationChannel.Sms, everything).Channel);
    }

    /// <summary>
    /// The three statements of this rule — validator, value object, aggregate — must agree. This is the
    /// aggregate's half: a recipient the value object accepts and the channel can deliver by queues without
    /// throwing. The validator's half is asserted in its own test file.
    /// </summary>
    [Fact]
    public void The_aggregate_accepts_what_the_value_object_accepts_for_the_matching_channel()
    {
        Assert.NotNull(Queue(NotificationChannel.InApp, UserOnly()));
        Assert.NotNull(Queue(NotificationChannel.Email, EmailOnly()));
        Assert.NotNull(Queue(NotificationChannel.Sms, PhoneOnly()));
    }
}
