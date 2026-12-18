using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.UpdateProjectType;

public sealed class UpdateProjectTypeCommandValidator : AbstractValidator<UpdateProjectTypeCommand>
{
    public UpdateProjectTypeCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(ProjectType.MaxNameLength);
    }
}
