using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerApproval;

public sealed class SetPartnerApprovalCommandValidator : AbstractValidator<SetPartnerApprovalCommand>
{
    public SetPartnerApprovalCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Reason).MaximumLength(1000);
    }
}
