using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;

/// <summary>
/// Stateless validation of an update-campaign request. Mirrors the create's format and period rules, minus the
/// initial status (the update has no status field — lifecycle moves through its own endpoint). Campaign type
/// existence is stateful and is checked in the handler.
/// </summary>
public sealed class UpdateCampaignCommandValidator : AbstractValidator<UpdateCampaignCommand>
{
    public UpdateCampaignCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(c => c.Description).MaximumLength(2000);

        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);

        RuleFor(c => c.CampaignTypeId)
            .Must(id => id is { } value && value != Guid.Empty)
            .WithMessage("Campaign type is required.");

        RuleFor(c => c.StartDate).NotNull().WithMessage("Start date is required.");
        RuleFor(c => c.EndDate).NotNull().WithMessage("End date is required.");

        RuleFor(c => c)
            .Must(c => CampaignPeriod.TryCreate(c.StartDate!.Value, c.EndDate!.Value, out _))
            .When(c => c.StartDate is not null && c.EndDate is not null)
            .WithName(nameof(UpdateCampaignCommand.EndDate))
            .WithMessage("The end date cannot be earlier than the start date.");
    }
}
