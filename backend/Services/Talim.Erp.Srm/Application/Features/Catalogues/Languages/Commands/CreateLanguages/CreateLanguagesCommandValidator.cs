using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.CreateLanguages;

public sealed class CreateLanguagesCommandValidator : AbstractValidator<CreateLanguagesCommand>
{
    public CreateLanguagesCommandValidator()
    {
        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Language name is required.")
            .MaximumLength(Language.MaxNameLength);
    }
}
