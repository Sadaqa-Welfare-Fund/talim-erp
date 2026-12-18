using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.UpdateLanguage;

public sealed class UpdateLanguageCommandValidator : AbstractValidator<UpdateLanguageCommand>
{
    public UpdateLanguageCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(Language.MaxNameLength);
    }
}
