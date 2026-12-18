using FluentValidation;

namespace Talim.Erp.Notifications.Application.Features.Preferences.Commands.UpsertNotificationPreference;

public sealed class UpsertNotificationPreferenceCommandValidator : AbstractValidator<UpsertNotificationPreferenceCommand>
{
    public UpsertNotificationPreferenceCommandValidator()
    {
        // The UserId rule that used to live here went with the field: the command sets the caller's preference
        // and has nobody to name. Kept rather than deleted because ValidationBehavior fails open — with no
        // registered validator it forwards a request unchecked — so an empty file here would be
        // indistinguishable from no validation at all.
        //
        // Channel is a SmartEnum the endpoint resolves before building the command, so a null reaches this only
        // from an in-process caller that constructed it by hand. That is exactly the caller a validator is for.
        RuleFor(c => c.Channel)
            .NotNull()
            .WithMessage("Channel must name a known notification channel.");
    }
}
