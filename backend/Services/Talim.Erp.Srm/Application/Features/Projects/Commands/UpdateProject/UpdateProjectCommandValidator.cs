using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;

public sealed class UpdateProjectCommandValidator : AbstractValidator<UpdateProjectCommand>
{
    public UpdateProjectCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Title).NotEmpty().MaximumLength(300);
        RuleFor(c => c.PartnerId).Must(id => id is { } v && v != Guid.Empty).WithMessage("Partner is required.");

        RuleFor(c => c.StartDate).NotNull().WithMessage("Start date is required.");
        // isOngoing XOR endDate: ongoing ⇒ no end; fixed-term ⇒ an end is required. Two rules so each condition
        // binds to its own validator (a single chained `.When` would apply to both).
        RuleFor(c => c.EndDate).Null().When(c => c.IsOngoing)
            .WithMessage("An ongoing project must not have an end date.");
        RuleFor(c => c.EndDate).NotNull().When(c => !c.IsOngoing)
            .WithMessage("An end date is required unless the project is ongoing.");
        // Order rule when both dates are present.
        RuleFor(c => c)
            .Must(c => c.StartDate is { } s && ProjectPeriod.TryCreate(s, c.EndDate, out _))
            .When(c => c.StartDate is not null && c.EndDate is not null)
            .WithMessage("A project's start date cannot be after its end date.");
        // Optional reference, but a PRESENT empty Guid is a 400 naming the field (NotEmpty() on Guid?
        // compares against null and would let Guid.Empty through to the FK).
        RuleFor(c => c.CityId)
            .Must(id => id is null || id.Value != Guid.Empty)
            .WithMessage("The city id, when supplied, must not be empty.");
        RuleFor(c => c.Description).MaximumLength(2000);

        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);
        RuleFor(c => c.Priority!)
            .Must(p => SmartEnum<ProjectPriority>.TryFromName(p, ignoreCase: true, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Priority))
            .WithMessage("'{PropertyValue}' is not a valid priority.");
        RuleFor(c => c.TargetQty).GreaterThanOrEqualTo(0).When(c => c.TargetQty is not null);
        RuleFor(c => c.BeneficiaryCount).GreaterThanOrEqualTo(0).When(c => c.BeneficiaryCount is not null);
    }
}
