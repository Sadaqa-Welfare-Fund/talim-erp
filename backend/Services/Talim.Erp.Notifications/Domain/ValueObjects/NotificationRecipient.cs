using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.Notifications.Domain.ValueObjects;

public sealed class NotificationRecipient : ValueObject
{
    private NotificationRecipient()
    {
        UserId = string.Empty;
    }

    private NotificationRecipient(string userId, string? email, string? phoneNumber)
    {
        UserId = userId;
        Email = email;
        PhoneNumber = phoneNumber;
    }

    public string UserId { get; }

    public string? Email { get; }

    public string? PhoneNumber { get; }

    /// <summary>
    /// A recipient must identify somebody — by local user UUID, by email address, or by phone number. Any one
    /// of the three will do here, because <em>which</em> one is needed depends on the channel and this type is
    /// built before anyone has said what the notification is for:
    /// <c>QueueNotificationCommandHandler</c> constructs the recipient and then hands it to
    /// <see cref="Aggregates.Notification.Queue"/>, which is where the channel arrives and where the
    /// channel-specific requirement is enforced.
    /// <para>
    /// This required a <em>contact method</em> — an email or a phone — which made a user id insufficient on its
    /// own and so refused every in-app notification addressed the only way in-app can be addressed.
    /// <c>InAppNotificationChannel</c> reads neither field: it resolves <see cref="UserId"/> to the external
    /// subject and publishes to that user's group. The rule was asking for a value the channel discards.
    /// </para>
    /// <para>
    /// A userless recipient is still supported and still the reason this is not simply "a user id is required":
    /// an invitation emailed to somebody with no local account carries an address and no id.
    /// </para>
    /// </summary>
    public static NotificationRecipient Create(string userId, string? email, string? phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(userId)
            && string.IsNullOrWhiteSpace(email)
            && string.IsNullOrWhiteSpace(phoneNumber))
        {
            // DomainValidationException, not ArgumentException: the middleware maps the first to 400 and the
            // second to 500, and on the integration-event path a generic fault is classified as transient and
            // retried until it dead-letters. A malformed recipient is a bad request, and should read as one.
            throw new DomainValidationException(
                "A recipient must carry at least one of a user id, an email address or a phone number.");
        }

        return new NotificationRecipient(userId ?? string.Empty, email, phoneNumber);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return UserId;
        yield return Email;
        yield return PhoneNumber;
    }
}


