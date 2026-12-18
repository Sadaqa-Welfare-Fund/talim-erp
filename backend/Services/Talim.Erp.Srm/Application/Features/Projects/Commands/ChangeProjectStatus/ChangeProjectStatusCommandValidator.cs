using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.ChangeProjectStatus;

/// <summary>
/// Stateless validation of the target: a known <c>ProjectStatus</c> name, and a reason present when the target is
/// Rejected. Whether the transition is <em>legal</em> from the current status is a domain rule enforced by the
/// aggregate, not here.
/// </summary>
public sealed class ChangeProjectStatusCommandValidator : AbstractValidator<ChangeProjectStatusCommand>
{
    public ChangeProjectStatusCommandValidator()
    {
        RuleFor(c => c.Status)
            .NotEmpty()
            .Must(status => SmartEnum<ProjectStatus>.TryFromName(status, ignoreCase: true, out _))
            .WithMessage("'{PropertyValue}' is not a valid ProjectStatus.");

        RuleFor(c => c.Reason)
            .NotEmpty()
            .When(c => SmartEnum<ProjectStatus>.TryFromName(c.Status, ignoreCase: true, out var s) && s == ProjectStatus.Rejected)
            .WithMessage("A reason is required to reject a project.");

        // Deliberately not conditioned on the target status. This one field is stored in two different columns —
        // RejectionReason when rejecting, CancellationReason when cancelling — so copying the Rejected condition
        // from the rule above would leave the cancellation path unbounded, where the reason is optional but still
        // persisted. MaximumLength passes a null value on its own, so no condition is needed.
        RuleFor(c => c.Reason).MaximumLength(Project.MaxReasonLength);
    }
}
