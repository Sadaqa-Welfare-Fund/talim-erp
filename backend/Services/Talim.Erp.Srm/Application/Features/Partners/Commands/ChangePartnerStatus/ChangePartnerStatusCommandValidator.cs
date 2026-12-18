using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.ChangePartnerStatus;

/// <summary>
/// Stateless validation of the target status: present and a known <c>PartnerStatus</c>
/// name. Whether the transition is *legal* from the current status is a domain
/// rule enforced by the aggregate, not here. A failure maps to Result.Invalid.
/// </summary>
public sealed class ChangePartnerStatusCommandValidator : AbstractValidator<ChangePartnerStatusCommand>
{
    public ChangePartnerStatusCommandValidator()
    {
        RuleFor(c => c.Status)
            .NotEmpty()
            .Must(status => SmartEnum<PartnerStatus>.TryFromName(status, ignoreCase: true, out _))
            .WithMessage("'{PropertyValue}' is not a valid PartnerStatus.");
    }
}
