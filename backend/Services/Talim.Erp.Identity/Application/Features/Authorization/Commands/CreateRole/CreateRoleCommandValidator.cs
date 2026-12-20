using FluentValidation;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.CreateRole;

public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(c => c.Key)
            .NotEmpty()
            .WithMessage("Role key is required.")
            .MaximumLength(200)
            .WithMessage("Role key must be 200 characters or fewer.");

        // Description maps to a HasMaxLength(500) column (RoleConfiguration) and Role.Create does not guard
        // length, so a >500-char value would surface as a DbUpdateException (HTTP 500) instead of a clean 400.
        RuleFor(c => c.Description)
            .MaximumLength(500)
            .WithMessage("Role description must be 500 characters or fewer.");
    }
}
