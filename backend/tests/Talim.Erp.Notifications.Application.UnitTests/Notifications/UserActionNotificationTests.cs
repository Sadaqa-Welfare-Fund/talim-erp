using Talim.Erp.Notifications.Contracts.Messaging;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

/// <summary>
/// Pins the pair builder's contract: two events per act (never one, never zero for a real recipient), one
/// correlation minted per call, plain-text in-app half, template-keyed email half, and a metadata copy the
/// caller's dictionary never feels.
/// </summary>
public sealed class UserActionNotificationTests
{
    private static IReadOnlyList<NotificationRequestedIntegrationEvent> Build(
        Guid? recipient = null,
        IReadOnlyDictionary<string, string>? metadata = null,
        string? correlationId = null) =>
        UserActionNotification.Build(
            "Srm",
            recipient ?? Guid.NewGuid(),
            "A task was assigned to you",
            "You have been assigned the task \"Collect the MoU\".",
            "srm.task-assigned",
            metadata,
            correlationId);

    [Fact]
    public void One_act_produces_the_inapp_and_email_pair()
    {
        var recipient = Guid.NewGuid();

        var pair = Build(recipient);

        Assert.Equal(2, pair.Count);
        var inApp = Assert.Single(pair, e => e.Channel == NotificationChannel.InApp);
        var email = Assert.Single(pair, e => e.Channel == NotificationChannel.Email);
        Assert.Equal(recipient.ToString(), inApp.RecipientUserId);
        Assert.Equal(recipient.ToString(), email.RecipientUserId);
        Assert.Equal(inApp.Subject, email.Subject);
        Assert.Equal(inApp.Body, email.Body);
        Assert.Same(inApp.Metadata, email.Metadata);
    }

    [Fact]
    public void The_pair_shares_one_correlation_and_carries_distinct_event_ids()
    {
        var pair = Build();

        Assert.Equal(pair[0].CorrelationId, pair[1].CorrelationId);
        Assert.False(string.IsNullOrWhiteSpace(pair[0].CorrelationId));
        Assert.NotEqual(pair[0].EventId, pair[1].EventId);
    }

    /// <summary>The correlation id means "this act": two acts must never share one, or a future delivery
    /// idempotency key would dedupe them against each other.</summary>
    [Fact]
    public void Two_acts_mint_two_correlations()
    {
        var first = Build();
        var second = Build();

        Assert.NotEqual(first[0].CorrelationId, second[0].CorrelationId);
    }

    [Fact]
    public void A_caller_supplied_correlation_is_honored()
    {
        var pair = Build(correlationId: "act-42");

        Assert.Equal("act-42", pair[0].CorrelationId);
        Assert.Equal("act-42", pair[1].CorrelationId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void An_absent_recipient_produces_nothing(string? recipientRaw)
    {
        Guid? recipient = recipientRaw is null ? null : Guid.Parse(recipientRaw);

        // Calls the builder directly: the local Build() helper coalesces null to a real id on purpose
        // (every other test wants a recipient), which would hide exactly this case.
        var pair = UserActionNotification.Build(
            "Srm", recipient, "Subject", "Body", "srm.task-assigned");

        Assert.Empty(pair);
    }

    [Fact]
    public void The_inapp_half_never_carries_a_template_and_the_email_half_always_does()
    {
        var pair = Build();

        Assert.Null(Assert.Single(pair, e => e.Channel == NotificationChannel.InApp).TemplateKey);
        Assert.Equal("srm.task-assigned", Assert.Single(pair, e => e.Channel == NotificationChannel.Email).TemplateKey);
    }

    [Fact]
    public void Neither_half_carries_an_address_or_a_schedule()
    {
        foreach (var e in Build())
        {
            Assert.Null(e.RecipientEmail);
            Assert.Null(e.RecipientPhoneNumber);
            Assert.Null(e.ScheduledSendUtc);
        }
    }

    [Fact]
    public void Headline_and_message_are_defaulted_but_never_overwritten()
    {
        var defaulted = Build();
        Assert.Equal("A task was assigned to you", defaulted[0].Metadata!["Headline"]);
        Assert.Equal("You have been assigned the task \"Collect the MoU\".", defaulted[0].Metadata!["Message"]);

        var supplied = Build(metadata: new Dictionary<string, string> { ["Headline"] = "Custom headline" });
        Assert.Equal("Custom headline", supplied[0].Metadata!["Headline"]);
    }

    [Fact]
    public void The_callers_dictionary_is_never_mutated()
    {
        var callers = new Dictionary<string, string> { ["EntityType"] = "Task" };

        var pair = Build(metadata: callers);

        Assert.Single(callers);
        Assert.DoesNotContain("Headline", callers.Keys);
        Assert.Equal("Task", pair[0].Metadata!["EntityType"]);
    }
}
