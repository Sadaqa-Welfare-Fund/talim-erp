using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.SetCampaignTags;

/// <summary>Stateless validation of the set-tags command: the target id and the per-record cap. Whether each tag
/// exists and may be assigned is stateful and is checked in the handler.</summary>
public sealed class SetCampaignTagsCommandValidator : AbstractValidator<SetCampaignTagsCommand>
{
    public SetCampaignTagsCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty().WithMessage("A campaign id is required.");
        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);
    }
}
