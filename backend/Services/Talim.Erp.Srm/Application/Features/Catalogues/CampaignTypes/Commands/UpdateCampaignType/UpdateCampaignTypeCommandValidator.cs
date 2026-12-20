using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.UpdateCampaignType;

public sealed class UpdateCampaignTypeCommandValidator : AbstractValidator<UpdateCampaignTypeCommand>
{
    public UpdateCampaignTypeCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(CampaignType.MaxNameLength);
        RuleFor(c => c.Code).NotEmpty().Matches("^[A-Za-z]{3}$")
            .WithMessage("A campaign-type code must be exactly three letters.");
    }
}
