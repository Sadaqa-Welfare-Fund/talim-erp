using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;

public sealed class CreateProjectCommandValidator : AbstractValidator<CreateProjectCommand>
{
    /// <summary>How many years ahead of the current year a project's program year may be set.</summary>
    private const int MaxProjectYearsAhead = 10;

    public CreateProjectCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(300);
        // Optional reference, but a PRESENT empty Guid is a 400 naming the field (NotEmpty() on Guid?
        // compares against null and would let Guid.Empty through to the FK).
        RuleFor(c => c.CityId)
            .Must(id => id is null || id.Value != Guid.Empty)
            .WithMessage("The city id, when supplied, must not be empty.");
        RuleFor(c => c.Description).MaximumLength(2000);

        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);

        var maxYear = timeProvider.GetUtcNow().Year + MaxProjectYearsAhead;
        RuleFor(c => c.Year)
            .InclusiveBetween(Project.MinProjectYear, maxYear)
            .WithMessage($"Year must be between {Project.MinProjectYear} and {maxYear}.");

        Required(c => c.ProjectTypeId, "Project type is required.");
        Required(c => c.CampaignId, "Campaign is required.");
        Required(c => c.PartnerId, "Partner is required.");
        Required(c => c.CountryId, "Country is required.");
        Required(c => c.CurrencyId, "Currency is required.");
        RuleFor(c => c.ExchangeRateToBase).GreaterThan(0m);
        RuleFor(c => c.StartDate).NotNull();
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
        RuleFor(c => c.Priority!)
            .Must(p => SmartEnum<ProjectPriority>.TryFromName(p, ignoreCase: true, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Priority))
            .WithMessage("'{PropertyValue}' is not a valid priority.");
        RuleFor(c => c.TargetQty).GreaterThanOrEqualTo(0).When(c => c.TargetQty is not null);
        RuleFor(c => c.BeneficiaryCount).GreaterThanOrEqualTo(0).When(c => c.BeneficiaryCount is not null);
    }

    private void Required(System.Linq.Expressions.Expression<Func<CreateProjectCommand, Guid?>> sel, string msg) =>
        RuleFor(sel).Must(id => id is { } v && v != Guid.Empty).WithMessage(msg);
}
