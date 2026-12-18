namespace Talim.Erp.Notifications.Contracts.Messaging;

/// <summary>
/// Builds the standard InApp + Email event pair for "a user must act" / "something of yours changed"
/// notifications, so every producer states the same thing the same way. The email event carries the template
/// key; the in-app event keeps <c>TemplateKey: null</c> always — its stored subject/body ARE the inbox copy,
/// and the content builder is channel-blind, so a template on the in-app half would render email HTML into
/// the realtime payload on top of what the push path already does.
/// <para>
/// Self-notifications (recipient == actor) are allowed: a user who acts on their own item still gets the
/// records. Suppressing would need a rule about when already knowing means not being told, which is not
/// obvious — so there is no actor parameter here at all; nothing reads one.
/// </para>
/// <para>
/// The correlation id is minted PER ACT (unless the caller supplies one) and shared by the pair: it means
/// "this act", never "this entity", which is what a delivery-side idempotency key can safely be built on —
/// N acts on one entity must never dedupe against each other. Entity identity travels in metadata
/// (<c>EntityType</c>/<c>EntityId</c>), not here.
/// </para>
/// </summary>
public static class UserActionNotification
{
    /// <summary>
    /// Returns the InApp and Email notification events for a recipient, or an empty list when the recipient
    /// is absent — publishing nothing is the correct handling of "nobody to tell". The recipient is the
    /// canonical LOCAL user id; the email event carries no address (the notifications module resolves it at
    /// queue time from the user id, skipping the email cleanly when the user has none — the in-app twin
    /// still reaches them). <c>Headline</c>/<c>Message</c> tokens are defaulted from the subject/body into a
    /// COPY of the metadata, so a generic template renders the same copy as its in-app twin and the caller's
    /// dictionary is never mutated.
    /// </summary>
    public static IReadOnlyList<NotificationRequestedIntegrationEvent> Build(
        string sourceModule,
        Guid? recipientUserId,
        string subject,
        string body,
        string emailTemplateKey,
        IReadOnlyDictionary<string, string>? metadata = null,
        string? correlationId = null)
    {
        if (recipientUserId is null || recipientUserId.Value == Guid.Empty)
        {
            return [];
        }

        var tokens = metadata is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string>(metadata);
        tokens.TryAdd("Headline", subject);
        tokens.TryAdd("Message", body);

        var correlation = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString()
            : correlationId;

        var recipient = recipientUserId.Value.ToString();

        return
        [
            new NotificationRequestedIntegrationEvent(
                EventId: Guid.NewGuid(),
                SourceModule: sourceModule,
                RecipientUserId: recipient,
                RecipientEmail: null,
                RecipientPhoneNumber: null,
                Channel: NotificationChannel.InApp,
                Subject: subject,
                Body: body,
                TemplateKey: null,
                ScheduledSendUtc: null,
                CorrelationId: correlation,
                Metadata: tokens),
            new NotificationRequestedIntegrationEvent(
                EventId: Guid.NewGuid(),
                SourceModule: sourceModule,
                RecipientUserId: recipient,
                RecipientEmail: null,
                RecipientPhoneNumber: null,
                Channel: NotificationChannel.Email,
                Subject: subject,
                Body: body,
                TemplateKey: emailTemplateKey,
                ScheduledSendUtc: null,
                CorrelationId: correlation,
                Metadata: tokens),
        ];
    }
}
