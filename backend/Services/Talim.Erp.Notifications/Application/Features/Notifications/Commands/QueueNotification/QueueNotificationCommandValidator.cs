using Talim.Erp.Notifications.Domain.Enums;
using FluentValidation;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;

public sealed class QueueNotificationCommandValidator : AbstractValidator<QueueNotificationCommand>
{
    public QueueNotificationCommandValidator()
    {
        // RecipientUserId is optional: a notification can target a "userless" recipient identified
        // only by a contact method (e.g. an invitation email to someone with no local account yet).
        // When present it must be the recipient's canonical local UUID.
        When(x => !string.IsNullOrWhiteSpace(x.RecipientUserId), () =>
        {
            RuleFor(x => x.RecipientUserId)
                .Must(id => Guid.TryParse(id, out _))
                .WithMessage("RecipientUserId must be a valid GUID when provided.");
        });

        When(x => string.IsNullOrWhiteSpace(x.TemplateKey), () =>
        {
            RuleFor(x => x.Subject)
                .NotEmpty()
                .MaximumLength(200);

            RuleFor(x => x.Body)
                .NotEmpty();
        });

        RuleFor(x => x.Subject)
            .MaximumLength(200);

        // SMS has no registered channel handler yet (only Email and InApp are wired). Reject it up-front with a
        // clear message; otherwise a queued Sms notification is accepted, then fails every delivery attempt with
        // "No notification channel registered for 'Sms'" and exhausts its attempt budget. Remove this rule when
        // an SMS provider is added.
        RuleFor(x => x.Channel)
            .Must(channel => channel != NotificationChannel.Sms)
            .WithMessage("SMS channel is not yet supported.");

        // Channel-conditional recipient rules: a channel can only deliver through the matching contact method,
        // and a malformed recipient would otherwise be accepted and burn all delivery attempts. Validate the
        // contact method the selected channel actually uses.
        //
        // Email is the lenient one, and only exactly as lenient as the lookup that backs it: the handler
        // resolves an address from a user id at queue time (skipping the send when the user has none), so a
        // user id suffices. A phone number does not — nothing resolves an email from it, and admitting it
        // would let the request skip silently instead of failing loudly here. SMS stays strict for the same
        // decision rule inverted: no directory lookup exists for phone numbers.
        When(x => x.Channel == NotificationChannel.Email, () =>
        {
            RuleFor(x => x)
                .Must(command =>
                    !string.IsNullOrWhiteSpace(command.RecipientUserId)
                    || !string.IsNullOrWhiteSpace(command.RecipientEmail))
                .WithMessage("Email notifications require a RecipientEmail or a RecipientUserId to resolve one from.");
        });

        // Leniency covers the ABSENT address, never a malformed one: a supplied address must be a real one.
        When(x => x.Channel == NotificationChannel.Email && !string.IsNullOrWhiteSpace(x.RecipientEmail), () =>
        {
            RuleFor(x => x.RecipientEmail)
                .EmailAddress()
                .WithMessage("RecipientEmail must be a valid email address.");
        });

        When(x => x.Channel == NotificationChannel.Sms, () =>
        {
            RuleFor(x => x.RecipientPhoneNumber)
                .NotEmpty()
                .WithMessage("RecipientPhoneNumber is required for SMS notifications.");
        });

        // The third of the set, and it was missing. An in-app message is delivered to a SignalR connection and
        // a connection belongs to a user id — InAppNotificationChannel reads neither the email nor the phone
        // number, so a user id is the only identifier it can deliver by.
        When(x => x.Channel == NotificationChannel.InApp, () =>
        {
            RuleFor(x => x.RecipientUserId)
                .NotEmpty()
                .WithMessage("RecipientUserId is required for in-app notifications.");
        });

        // A recipient must identify somebody — on every channel. Which identifier is the three rules above.
        //
        // This read "email or phone number", which made a user id insufficient on its own and so refused every
        // in-app notification addressed the only way in-app can be addressed. Because validation runs ahead of
        // the aggregate, that refusal was the one callers met: the consumer classifies Invalid as permanent and
        // drops the message, so an in-app notification was discarded with a log line rather than delivered.
        RuleFor(x => x)
            .Must(command =>
                !string.IsNullOrWhiteSpace(command.RecipientUserId)
                || !string.IsNullOrWhiteSpace(command.RecipientEmail)
                || !string.IsNullOrWhiteSpace(command.RecipientPhoneNumber))
            .WithMessage("A recipient must carry at least one of a user id, an email address or a phone number.");
    }
}


