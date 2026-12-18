using FluentValidation;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    /// <summary>
    /// Keycloak enforces the realm's own password policy and rejects a weak value itself, so this floor only
    /// catches the obviously-empty case before spending a round trip on it.
    /// </summary>
    private const int MinimumTemporaryPasswordLength = 8;

    public CreateUserCommandValidator()
    {
        RuleFor(c => c.Email)
            .NotEmpty()
            .WithMessage("Email is required.")
            .EmailAddress()
            .WithMessage("Email must be a valid email address.")
            .MaximumLength(255)
            .WithMessage("Email must be 255 characters or fewer.");

        RuleFor(c => c.DisplayName)
            .NotEmpty()
            .WithMessage("Display name is required.")
            .MaximumLength(200)
            .WithMessage("Display name must be 200 characters or fewer.");

        // Only when present: null is the standard (credential-less) create, which is the normal path.
        RuleFor(c => c.TemporaryPassword!)
            .MinimumLength(MinimumTemporaryPasswordLength)
            .WithMessage($"Temporary password must be at least {MinimumTemporaryPasswordLength} characters.")
            .When(c => c.TemporaryPassword is not null);
    }
}
