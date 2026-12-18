using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.UpdatePartnerType;

public sealed class UpdatePartnerTypeCommandValidator : AbstractValidator<UpdatePartnerTypeCommand>
{
    public UpdatePartnerTypeCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(PartnerType.MaxNameLength);
    }
}
