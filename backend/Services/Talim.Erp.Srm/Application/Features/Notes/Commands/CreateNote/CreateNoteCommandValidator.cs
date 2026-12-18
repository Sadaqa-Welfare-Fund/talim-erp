using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;

public sealed class CreateNoteCommandValidator : AbstractValidator<CreateNoteCommand>
{
    public CreateNoteCommandValidator()
    {
        RuleFor(c => c.Body).NotEmpty().MaximumLength(Note.MaxBodyLength);
        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);
        RuleFor(c => c.DocumentIds!.Count)
            .LessThanOrEqualTo(Note.MaxDocuments)
            .When(c => c.DocumentIds is not null)
            .OverridePropertyName(nameof(CreateNoteCommand.DocumentIds))
            .WithMessage($"A note can carry at most {Note.MaxDocuments} documents.");

        // Not a payload field — the endpoint reads it from the authenticated request. Null here means the
        // caller could not be resolved to a local user, which is a failure worth naming rather than a note
        // written under nobody.
        RuleFor(c => c.AuthorUserId).Must(id => id is { } v && v != Guid.Empty)
            .WithMessage("The author could not be resolved.");

        // The exactly-one-owner rule is stateless — it reads the payload and nothing else — so it belongs here
        // as well as in the aggregate. The domain guard is what makes it unbypassable; this is what makes it a
        // 400 with a readable message rather than a business-rule exception.
        RuleFor(c => c)
            .Must(c => OwnerCount(c) == 1)
            .WithName(nameof(CreateNoteCommand.PartnerId))
            .WithMessage("A note must reference exactly one of partner, campaign, project, contact or task.");

        // A note about a TASK cannot ask for a follow-up: a note attaches to five owner kinds and a task to
        // four, so there is no owner to pass on. Stated here beside the exactly-one-owner rule because it is
        // the same kind of rule — it reads the payload and nothing else.
        //
        // Refusing rather than relocating. Inheriting the source task's own owner is expressible — the task
        // names exactly one of the four — but it would file the follow-up against a different record than the
        // note, with nothing on either explaining why.
        //
        // The frontend disables the option for these notes. That is a courtesy; this is the rule, and the
        // endpoint is reachable without the frontend.
        RuleFor(c => c.FollowUp!)
            .Must((c, _) => !HasOwner(c.TaskId))
            .When(c => c.FollowUp is not null)
            .WithMessage("A note written about a task cannot request a follow-up, because a task cannot own a task.");

        // The follow-up's own fields. Unconditionally required once the block is present — that is the whole
        // reason it is one nullable object rather than five nullable fields.
        When(c => c.FollowUp is not null, () =>
        {
            RuleFor(c => c.FollowUp!.Title).NotEmpty().MaximumLength(TaskItem.MaxTitleLength);
            RuleFor(c => c.FollowUp!.DueAt).NotEmpty();

            RuleFor(c => c.FollowUp!.TaskTypeId).Must(HasOwner)
                .WithMessage("A follow-up task type is required.");
            RuleFor(c => c.FollowUp!.AssigneeUserId).Must(HasOwner)
                .WithMessage("A follow-up assignee is required.");

            // Membership of a closed set — stateless, so it belongs here. Absent is legal: the handler defaults
            // it, exactly as the task endpoint does. Mirrors CreateTaskCommandValidator rather than sharing
            // with it: the two writes are on divergent paths and a shared rule would freeze them together.
            RuleFor(c => c.FollowUp!.Priority!)
                .Must(p => SmartEnum<TaskItemPriority>.TryFromName(p, ignoreCase: true, out _))
                .When(c => !string.IsNullOrWhiteSpace(c.FollowUp!.Priority))
                .WithMessage("'{PropertyValue}' is not a valid priority.");
        });
    }

    private static int OwnerCount(CreateNoteCommand c) =>
        new[] { c.PartnerId, c.CampaignId, c.ProjectId, c.ContactId, c.TaskId }
            .Count(id => id is { } v && v != Guid.Empty);

    /// <summary>An all-zeroes id is not a reference — the same reading the aggregate's own guard takes, so a
    /// default cannot reach a foreign key by looking present.</summary>
    private static bool HasOwner(Guid? id) => id is { } v && v != Guid.Empty;
}
