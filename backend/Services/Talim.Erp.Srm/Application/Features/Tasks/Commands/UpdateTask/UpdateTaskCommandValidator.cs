using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.UpdateTask;

public sealed class UpdateTaskCommandValidator : AbstractValidator<UpdateTaskCommand>
{
    public UpdateTaskCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Title).NotEmpty().MaximumLength(TaskItem.MaxTitleLength);
        RuleFor(c => c.Description).MaximumLength(TaskItem.MaxDescriptionLength);
        RuleFor(c => c.DueAt).NotEmpty();

        RuleFor(c => c.TaskTypeId).Must(id => id is { } v && v != Guid.Empty)
            .WithMessage("Task type is required.");
        RuleFor(c => c.AssigneeUserId).Must(id => id is { } v && v != Guid.Empty)
            .WithMessage("Assignee is required.");

        RuleFor(c => c.Priority!)
            .Must(p => SmartEnum<TaskItemPriority>.TryFromName(p, ignoreCase: true, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Priority))
            .WithMessage("'{PropertyValue}' is not a valid priority.");

        // The cap is over the normalized set, so a repeated id never pushes a request over it.
        RuleFor(c => c.TagIds)
            .Must(TagAssignment.WithinCap)
            .WithMessage(TagAssignment.TooManyTagsMessage);

        // Exactly one, on an update as on a create. Supplying none no longer detaches the task — the edit is a
        // full replace, and a task with no owner is a state the aggregate refuses, so there is nothing for the
        // omission to mean. Re-targeting to a different owner is unaffected.
        RuleFor(c => c)
            .Must(c => OwnerCount(c) == 1)
            .WithName(nameof(UpdateTaskCommand.PartnerId))
            .WithMessage("A task must reference exactly one of partner, campaign, project or contact.");
    }

    private static int OwnerCount(UpdateTaskCommand c) =>
        new[] { c.PartnerId, c.CampaignId, c.ProjectId, c.ContactId }
            .Count(id => id is { } v && v != Guid.Empty);
}
