using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.CreateRedFlags;

public sealed class CreateRedFlagsCommandValidator : AbstractValidator<CreateRedFlagsCommand>
{
    public CreateRedFlagsCommandValidator()
    {
        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Red flag name is required.")
            .MaximumLength(RedFlag.MaxNameLength);
    }
}
