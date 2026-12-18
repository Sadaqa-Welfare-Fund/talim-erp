using FluentValidation;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;

public sealed class SetProjectPauseCommandValidator : AbstractValidator<SetProjectPauseCommand>
{
    public SetProjectPauseCommandValidator()
    {
        // Reason is optional. MaximumLength passes a null value on its own, so no When is needed to say so.
        RuleFor(c => c.Reason).MaximumLength(Project.MaxReasonLength);
    }
}
