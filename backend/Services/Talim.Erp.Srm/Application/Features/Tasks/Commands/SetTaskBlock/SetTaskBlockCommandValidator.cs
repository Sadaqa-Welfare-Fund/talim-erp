using FluentValidation;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.SetTaskBlock;

public sealed class SetTaskBlockCommandValidator : AbstractValidator<SetTaskBlockCommand>
{
    public SetTaskBlockCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        // Bounded unconditionally: the reason is optional on the block path and ignored on the unblock path,
        // and MaximumLength passes a null value on its own.
        RuleFor(c => c.Reason).MaximumLength(TaskItem.MaxReasonLength);
    }
}
