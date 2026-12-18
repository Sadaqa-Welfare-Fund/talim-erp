using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.CreateProjectTypes;

public sealed class CreateProjectTypesCommandValidator : AbstractValidator<CreateProjectTypesCommand>
{
    public CreateProjectTypesCommandValidator()
    {
        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Project type name is required.")
            .MaximumLength(ProjectType.MaxNameLength);
    }
}
