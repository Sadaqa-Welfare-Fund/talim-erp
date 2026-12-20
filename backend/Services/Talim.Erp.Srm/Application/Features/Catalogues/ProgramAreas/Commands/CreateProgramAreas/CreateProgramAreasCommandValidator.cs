using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.CreateProgramAreas;

public sealed class CreateProgramAreasCommandValidator : AbstractValidator<CreateProgramAreasCommand>
{
    public CreateProgramAreasCommandValidator()
    {
        RuleFor(c => c.Items).NotEmpty();

        RuleForEach(c => c.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.Name)
                .NotEmpty().WithMessage("Program area name is required.")
                .MaximumLength(ProgramArea.MaxNameLength);
            item.RuleFor(i => i.Description).MaximumLength(ProgramArea.MaxDescriptionLength);
        });
    }
}
