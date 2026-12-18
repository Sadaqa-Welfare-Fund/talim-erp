using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Domain.Campaigns.Enums;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.ChangeCampaignStatus;

/// <summary>
/// Stateless validation of the target status: present and a known <c>CampaignStatus</c> name. Whether the
/// transition is *legal* from the current status is a domain rule enforced by the aggregate, not here.
/// </summary>
public sealed class ChangeCampaignStatusCommandValidator : AbstractValidator<ChangeCampaignStatusCommand>
{
    public ChangeCampaignStatusCommandValidator()
    {
        RuleFor(c => c.Status)
            .NotEmpty()
            .Must(status => SmartEnum<CampaignStatus>.TryFromName(status, ignoreCase: true, out _))
            .WithMessage("'{PropertyValue}' is not a valid CampaignStatus.");
    }
}
