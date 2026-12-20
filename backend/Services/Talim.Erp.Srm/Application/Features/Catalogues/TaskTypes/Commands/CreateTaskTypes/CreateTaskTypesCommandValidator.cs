using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.CreateTaskTypes;

public sealed class CreateTaskTypesCommandValidator : AbstractValidator<CreateTaskTypesCommand>
{
    public CreateTaskTypesCommandValidator()
    {
        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Task type name is required.")
            .MaximumLength(TaskType.MaxNameLength);
    }
}
