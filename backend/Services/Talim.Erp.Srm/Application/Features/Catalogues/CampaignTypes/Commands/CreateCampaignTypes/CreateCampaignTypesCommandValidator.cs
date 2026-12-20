using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.CreateCampaignTypes;

public sealed class CreateCampaignTypesCommandValidator : AbstractValidator<CreateCampaignTypesCommand>
{
    public CreateCampaignTypesCommandValidator()
    {
        RuleFor(c => c.Types).NotEmpty();

        RuleForEach(c => c.Types).ChildRules(t =>
        {
            t.RuleFor(x => x.Name).NotEmpty().WithMessage("Campaign type name is required.").MaximumLength(CampaignType.MaxNameLength);
            t.RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Campaign type code is required.")
                .Matches("^[A-Za-z]{3}$").WithMessage("A campaign-type code must be exactly three letters.");
        });
    }
}
