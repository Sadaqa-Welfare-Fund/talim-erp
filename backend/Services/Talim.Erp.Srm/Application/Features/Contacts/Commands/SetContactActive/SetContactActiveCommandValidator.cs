using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactActive;

/// <summary>
/// Stateless validation of the set-active command. <c>IsActive</c> is a boolean with nothing to validate; only
/// the target id is guarded so an empty id is a 400 rather than reaching the repository as a not-found.
/// </summary>
public sealed class SetContactActiveCommandValidator : AbstractValidator<SetContactActiveCommand>
{
    public SetContactActiveCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty().WithMessage("A contact id is required.");
    }
}
