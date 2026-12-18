using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Exceptions;

namespace Talim.Erp.Notifications.Domain.UnitTests.ValueObjects;

/// <summary>
/// What identifies a recipient. The rule here is only "somebody is identified" — <em>which</em> identifier a
/// notification needs depends on its channel, and this type is built before the channel is known, so that half
/// lives on <c>Notification.Queue</c>.
/// </summary>
public class NotificationRecipientTests
{
    [Fact]
    public void Create_ReturnsRecipient_WhenContactProvided()
    {
        var recipient = NotificationRecipient.Create("user-123", "user@example.com", null);

        Assert.Equal("user-123", recipient.UserId);
        Assert.Equal("user@example.com", recipient.Email);
        Assert.Null(recipient.PhoneNumber);
    }

    /// <summary>
    /// This test asserted the opposite — that a user id without a contact method was refused. That rule made a
    /// user id insufficient on its own, and so refused every in-app notification addressed the only way in-app
    /// can be addressed: <c>InAppNotificationChannel</c> resolves the user id and reads neither the address nor
    /// the number.
    /// </summary>
    [Fact]
    public void Create_AllowsAUserIdAlone()
    {
        var recipient = NotificationRecipient.Create("user-123", null, null);

        Assert.Equal("user-123", recipient.UserId);
        Assert.Null(recipient.Email);
        Assert.Null(recipient.PhoneNumber);
    }

    [Fact]
    public void Create_AllowsAPhoneNumberAlone()
    {
        var recipient = NotificationRecipient.Create(string.Empty, null, "+13335557777");

        Assert.Equal(string.Empty, recipient.UserId);
        Assert.Equal("+13335557777", recipient.PhoneNumber);
    }

    [Fact]
    public void Create_AllowsEmptyUserId_ForUserlessRecipient()
    {
        // An invitation email targets someone with no local account yet: no userId, identified by email. This
        // is why the rule is "one of the three" rather than "a user id is required".
        var recipient = NotificationRecipient.Create(string.Empty, "invitee@example.com", null);

        Assert.Equal(string.Empty, recipient.UserId);
        Assert.Equal("invitee@example.com", recipient.Email);
    }

    /// <summary>The part of the old rule that survives: a recipient naming nobody is undeliverable by any
    /// means, so it is refused where it is obvious rather than wherever delivery is eventually attempted.</summary>
    [Theory]
    [InlineData("", null, null)]
    [InlineData("   ", "  ", "")]
    public void Create_Throws_WhenNothingIdentifiesAnybody(string userId, string? email, string? phone)
    {
        // DomainValidationException, not ArgumentException: the middleware maps the first to 400 and the second
        // to 500, and on the integration-event path a generic fault is retried until it dead-letters.
        Assert.Throws<DomainValidationException>(() => NotificationRecipient.Create(userId, email, phone));
    }
}
