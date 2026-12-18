using Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;
using Talim.Erp.Notifications.Domain.Enums;

namespace Talim.Erp.Notifications.Application.UnitTests;

public class QueueNotificationCommandValidatorTests
{
    private readonly QueueNotificationCommandValidator _validator = new();

    private static QueueNotificationCommand Command(
        string recipientUserId = "",
        string? email = "user@example.com",
        string? phone = null,
        NotificationChannel? channel = null) =>
        new(
            RecipientUserId: recipientUserId,
            RecipientEmail: email,
            RecipientPhoneNumber: phone,
            Channel: channel ?? NotificationChannel.Email,
            Subject: "Subject",
            Body: "Body",
            TemplateKey: null,
            Metadata: null,
            ScheduledSendUtc: null,
            CorrelationId: null);

    [Fact]
    public void UserlessRecipient_WithEmail_IsValid()
    {
        // Regression: invitation/system emails publish with an empty RecipientUserId.
        var result = _validator.Validate(Command(recipientUserId: ""));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidGuidUserId_IsValid()
    {
        var result = _validator.Validate(Command(recipientUserId: Guid.NewGuid().ToString()));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void NonGuidUserId_IsInvalid()
    {
        var result = _validator.Validate(Command(recipientUserId: "not-a-guid"));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(QueueNotificationCommand.RecipientUserId));
    }

    [Fact]
    public void NoEmailAndNoPhone_IsInvalid()
    {
        var result = _validator.Validate(Command(email: null, phone: null));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void EmailChannel_WithOnlyAPhone_IsInvalid()
    {
        // Leniency is scoped exactly to what the queue-time lookup covers: a user id resolves an address, a
        // phone number resolves nothing. Without this rule the blanket any-identifier check would accept the
        // command and the handler would skip it silently instead of the caller learning it was wrong.
        var result = _validator.Validate(Command(email: null, phone: "+61400000000"));

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            e => e.ErrorMessage.Contains("RecipientUserId to resolve", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EmailChannel_WithMalformedEmail_IsInvalid()
    {
        var result = _validator.Validate(Command(email: "not-an-email"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(QueueNotificationCommand.RecipientEmail));
    }

    [Fact]
    public void SmsChannel_IsRejected_UntilSupported()
    {
        // SMS has no channel handler yet: it must be rejected up-front rather than queued to fail repeatedly.
        var result = _validator.Validate(Command(email: null, phone: "+61400000000", channel: NotificationChannel.Sms));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(QueueNotificationCommand.Channel));
    }
}

/// <summary>
/// The channel/identifier rules — the layer that actually gates both entry paths.
///
/// <para>
/// Validation runs on the mediator pipeline, so it refuses a command before the aggregate is built. That makes
/// it the rule callers meet: the HTTP endpoint answers 400, and the Wolverine consumer classifies
/// <c>Invalid</c> as permanent, logs it and <b>drops</b> the message. An in-app notification refused here is
/// discarded rather than retried, which is why this file — not the value object's — decides whether an in-app
/// producer works.
/// </para>
/// </summary>
public class QueueNotificationChannelIdentifierValidatorTests
{
    private const string UserId = "11111111-1111-1111-1111-111111111111";

    private readonly QueueNotificationCommandValidator _validator = new();

    private static QueueNotificationCommand Command(
        NotificationChannel channel,
        string recipientUserId = "",
        string? email = null,
        string? phone = null) =>
        new(
            RecipientUserId: recipientUserId,
            RecipientEmail: email,
            RecipientPhoneNumber: phone,
            Channel: channel,
            Subject: "Subject",
            Body: "Body",
            TemplateKey: null,
            Metadata: null,
            ScheduledSendUtc: null,
            CorrelationId: null);

    /// <summary>The case the change exists for: an in-app notification addressed the only way in-app can be
    /// addressed. This was refused, and the refusal is what dropped the first producer's messages.</summary>
    [Fact]
    public void InApp_WithAUserIdAndNoContact_IsValid()
    {
        var result = _validator.Validate(Command(NotificationChannel.InApp, recipientUserId: UserId));

        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }

    [Fact]
    public void InApp_WithoutAUserId_IsInvalid()
    {
        var result = _validator.Validate(
            Command(NotificationChannel.InApp, email: "user@example.com"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(QueueNotificationCommand.RecipientUserId));
    }

    /// <summary>Inverted by the queue-time-resolution change: a user id now suffices for the email channel,
    /// because the handler resolves the address from the user directory (and skips cleanly when the user has
    /// none). The strict assertion this replaced lives on only for identifiers no lookup backs — see
    /// <c>EmailChannel_WithOnlyAPhone_IsInvalid</c>.</summary>
    [Fact]
    public void Email_WithAUserIdButNoAddress_IsValid()
    {
        var result = _validator.Validate(Command(NotificationChannel.Email, recipientUserId: UserId));

        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }

    /// <summary>The part of the old blanket rule that survives: a recipient naming nobody at all.</summary>
    [Fact]
    public void NoIdentifierAtAll_IsInvalid()
    {
        var result = _validator.Validate(Command(NotificationChannel.InApp));

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            e => e.ErrorMessage.Contains("at least one of a user id", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>An identifier a channel does not use is not an error.</summary>
    [Fact]
    public void InApp_WithEverything_IsValid()
    {
        var result = _validator.Validate(Command(
            NotificationChannel.InApp, recipientUserId: UserId, email: "user@example.com", phone: "+13335557777"));

        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }
}
