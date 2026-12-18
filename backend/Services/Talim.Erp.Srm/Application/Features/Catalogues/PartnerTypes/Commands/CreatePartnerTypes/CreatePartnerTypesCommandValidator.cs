using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.CreatePartnerTypes;

public sealed class CreatePartnerTypesCommandValidator : AbstractValidator<CreatePartnerTypesCommand>
{
    public CreatePartnerTypesCommandValidator()
    {
        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Partner type name is required.")
            .MaximumLength(PartnerType.MaxNameLength);
    }
}
