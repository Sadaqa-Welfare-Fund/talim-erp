using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.ChangeTaskStatus;

/// <summary>
/// Stateless validation of the target: a known <c>TaskItemStatus</c> name. Whether the transition is
/// <em>legal</em> from the current status is a domain rule enforced by the aggregate, not here — the two are
/// different answers and a caller can tell them apart.
/// </summary>
public sealed class ChangeTaskStatusCommandValidator : AbstractValidator<ChangeTaskStatusCommand>
{
    public ChangeTaskStatusCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Status)
            .NotEmpty()
            .Must(status => SmartEnum<TaskItemStatus>.TryFromName(status, ignoreCase: true, out _))
            .WithMessage("'{PropertyValue}' is not a valid TaskItemStatus.");

        // Deliberately not conditioned on the target status. A task's only reason-carrying transition is the
        // cancellation, and its reason is optional — gating the bound on a target would leave the one path that
        // actually stores the value unbounded. MaximumLength passes a null value on its own, so no condition is
        // needed.
        RuleFor(c => c.Reason).MaximumLength(TaskItem.MaxReasonLength);
    }
}
