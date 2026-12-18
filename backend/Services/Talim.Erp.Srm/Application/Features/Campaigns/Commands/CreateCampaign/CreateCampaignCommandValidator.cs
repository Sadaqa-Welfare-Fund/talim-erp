using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;

/// <summary>
/// Stateless validation of a create-campaign request: format, the period invariant (start not after end) via
/// <see cref="CampaignPeriod.TryCreate"/>, and the initial-status membership. Campaign type existence is
/// stateful and is checked in the handler; the manager id is not validated at all — no user table exists yet.
/// </summary>
public sealed class CreateCampaignCommandValidator : AbstractValidator<CreateCampaignCommand>
{
    public CreateCampaignCommandValidator()
    {
        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(c => c.Description).MaximumLength(2000);

        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);

        // Both null and Guid.Empty, spelled out: NotEmpty() on a Guid? compares against default(Guid?), which
        // is null, so an empty Guid would slip past it and only be caught by the aggregate's guard.
        RuleFor(c => c.CampaignTypeId)
            .Must(id => id is { } value && value != Guid.Empty)
            .WithMessage("Campaign type is required.");

        RuleFor(c => c.StartDate).NotNull().WithMessage("Start date is required.");
        RuleFor(c => c.EndDate).NotNull().WithMessage("End date is required.");

        // The period rule, checked once through the value object's TryCreate — only when both dates are present,
        // so this reports the ordering, not the absence (the NotNull rules above own that).
        RuleFor(c => c)
            .Must(c => CampaignPeriod.TryCreate(c.StartDate!.Value, c.EndDate!.Value, out _))
            .When(c => c.StartDate is not null && c.EndDate is not null)
            .WithName(nameof(CreateCampaignCommand.EndDate))
            .WithMessage("The end date cannot be earlier than the start date.");

        // Initial status is optional and restricted to Draft or Active — the two states a campaign is born in.
        // This produces the 400; the factory's guard is the backstop for a caller that skips the pipeline.
        RuleFor(c => c.Status!)
            .Must(IsBirthStatus)
            .When(c => !string.IsNullOrWhiteSpace(c.Status))
            .WithMessage("Initial status must be 'Draft' or 'Active'.");
    }

    private static bool IsBirthStatus(string status) =>
        SmartEnum<CampaignStatus>.TryFromName(status, ignoreCase: true, out var resolved)
        && (resolved == CampaignStatus.Draft || resolved == CampaignStatus.Active);
}
