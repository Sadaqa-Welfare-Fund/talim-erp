using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.UpdateProgramArea;

public sealed class UpdateProgramAreaCommandValidator : AbstractValidator<UpdateProgramAreaCommand>
{
    public UpdateProgramAreaCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(ProgramArea.MaxNameLength);

        RuleFor(c => c.Description).MaximumLength(ProgramArea.MaxDescriptionLength);
    }
}
