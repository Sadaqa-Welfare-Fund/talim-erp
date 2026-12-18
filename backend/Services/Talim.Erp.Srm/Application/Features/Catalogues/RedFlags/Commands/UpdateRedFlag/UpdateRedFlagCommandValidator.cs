using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.UpdateRedFlag;

public sealed class UpdateRedFlagCommandValidator : AbstractValidator<UpdateRedFlagCommand>
{
    public UpdateRedFlagCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(RedFlag.MaxNameLength);
    }
}
