using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.CreateTask;

public sealed class CreateTaskCommandValidator : AbstractValidator<CreateTaskCommand>
{
    public CreateTaskCommandValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(TaskItem.MaxTitleLength);
        RuleFor(c => c.Description).MaximumLength(TaskItem.MaxDescriptionLength);

        // Deliberately no rule that DueAt must be in the future: recording something already missed is a real
        // use, and the list reports such a task as overdue, which is the point.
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

        // The exactly-one-owner rule is stateless — it reads the payload and nothing else — so it belongs here
        // as well as in the aggregate. The domain guard is what makes it unbypassable; this is what makes it a
        // 400 with a readable message rather than a business-rule exception.
        RuleFor(c => c)
            .Must(c => OwnerCount(c) == 1)
            .WithName(nameof(CreateTaskCommand.PartnerId))
            .WithMessage("A task must reference exactly one of partner, campaign, project or contact.");
    }

    private static int OwnerCount(CreateTaskCommand c) =>
        new[] { c.PartnerId, c.CampaignId, c.ProjectId, c.ContactId }
            .Count(id => id is { } v && v != Guid.Empty);
}
