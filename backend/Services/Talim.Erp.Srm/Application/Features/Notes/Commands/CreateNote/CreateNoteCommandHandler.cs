using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;

/// <summary>
/// Verifies every reference the payload names, then writes the note. Each check is a question owned by another
/// aggregate and asked through that aggregate's bespoke repository; the author is asked through the
/// cross-module <see cref="IUserDirectory"/> seam, because it names a user in Identity rather than a row this
/// module can reach. The validator has already ruled on shape and on the exactly-one-owner rule — everything
/// here needs a query, which is what keeps it out of the validator.
/// <para>
/// The author does not come from the payload: the endpoint resolves it from the authenticated request. The
/// active-user check still earns its place, because resolving is not the same as being allowed — a caller whose
/// local mirror exists but has since been deactivated can still be holding a token that has not expired.
/// </para>
/// <para>
/// <strong>The one handler in the module that writes two aggregates.</strong> A follow-up request produces a
/// task alongside the note, and <c>TransactionBehavior</c> commits both or neither — Notes and Tasks are the
/// same module's <c>DbContext</c>, so golden rule #1 is satisfied rather than bent. The task's reference checks
/// are asked here, in the shape <c>CreateTaskCommandHandler</c> asks them, rather than by dispatching that
/// command: nesting one command inside another runs the pipeline twice and opens a transaction inside the one
/// already held. Roughly ten duplicated lines is the cheaper of the two.
/// </para>
/// </summary>
public sealed class CreateNoteCommandHandler(
    INoteRepository repository,
    ITaskTypeRepository taskTypes,
    IUserDirectory users,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts,
    ITaskRepository tasks,
    INoteReferenceNameResolver names,
    TimeProvider timeProvider,
    ITagRepository tags,
    IDocumentRepository documents) : IRequestHandler<CreateNoteCommand, Result<NoteDto>>
{
    public async ValueTask<Result<NoteDto>> Handle(CreateNoteCommand request, CancellationToken ct)
    {
        if (!await users.IsActiveUserAsync(request.AuthorUserId!.Value, ct))
        {
            return Invalid(nameof(request.AuthorUserId), "The author user id does not name an active user.");
        }

        var ownerError = await VerifyOwnerAsync(request, ct);
        if (ownerError is not null)
        {
            return ownerError;
        }

        // Everything the follow-up references is checked BEFORE either aggregate is constructed. The two are
        // written in one transaction, so a task reference that fails halfway would roll the note back anyway —
        // but the request would then have created and discarded a note to discover a bad task type, and the
        // failure reads better when nothing was attempted.
        var followUpError = await VerifyFollowUpAsync(request.FollowUp, ct);
        if (followUpError is not null)
        {
            return followUpError;
        }

        // A new note holds no tags, so a retired one is refused (rule A). Last of the checks and still before
        // anything is constructed — and since a note is append-only, this is the only time its tags are judged.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: [], ct) is { } tagError)
        {
            return Result<NoteDto>.Invalid(tagError);
        }

        // Attachments may be filed against any record — only existence is checked, and a removed document does
        // not exist as far as this is concerned. The endpoint has already gated on a document permission.
        if (await VerifyDocumentsAsync(request.DocumentIds, ct) is { } documentError)
        {
            return documentError;
        }

        var note = Note.Create(
            request.Body, request.AuthorUserId!.Value,
            request.PartnerId, request.CampaignId, request.ProjectId, request.ContactId, request.TaskId,
            isIncident: request.IsIncident,
            followUpRequired: request.FollowUp is not null,
            tagIds: request.TagIds,
            documentIds: request.DocumentIds);

        await repository.AddAsync(note, ct);

        TaskItem? followUpTask = null;
        if (request.FollowUp is { } followUp)
        {
            // The same repository the owner check reads through — a task is a task whether it is being verified
            // as a note's subject or written as its follow-up.
            followUpTask = BuildFollowUpTask(request, followUp, note.Id);
            await tasks.AddAsync(followUpTask, ct);
        }

        // The task is handed over rather than left to be read back. `AddAsync` only stages it — the repository's
        // save is a no-op and TransactionBehavior commits after this handler returns — so a lookup here would
        // find nothing and the response would report `followUpRequired: true` with `followUp: null`, which the
        // contract reads as "the task is gone" about a task created a line ago.
        var referenceNames = await names.ResolveAsync(note, followUpTask, ct);
        return Result<NoteDto>.Success(NoteMappers.ToDto(note, referenceNames));
    }

    /// <summary>
    /// The follow-up task: the note's own owner, its id as provenance, and no description — the note is the
    /// description, and <c>SourceNoteId</c> is what lets it stay in one place.
    /// <para>
    /// <strong>Priority is taken from the request and never derived from <see cref="CreateNoteCommand.IsIncident"/>.</strong>
    /// The frontend prefills High when the incident box is ticked, and leaves the field editable; deriving it
    /// here as well would overwrite a caller who deliberately chose otherwise, and would make that editable
    /// field a lie. The default is the task endpoint's default, unchanged.
    /// </para>
    /// </summary>
    private TaskItem BuildFollowUpTask(CreateNoteCommand request, NoteFollowUpInput followUp, Guid noteId)
    {
        // Blank is absent, not invalid: the validator's membership rule is skipped for a blank value, so
        // defaulting on null alone would hand `""` to FromName and turn a cleared field into a 500. Same
        // reading DateOnlyQueryBinder takes of `?to=` — an empty value is an omitted one.
        var priority = string.IsNullOrWhiteSpace(followUp.Priority)
            ? TaskItemPriority.Medium
            : SmartEnum<TaskItemPriority>.FromName(followUp.Priority, ignoreCase: true);

        // One clock reading, as CreateTaskCommandHandler takes: the creation event carries it.
        var nowUtc = timeProvider.GetUtcNow();

        // The owner is copied, not chosen. The validator has already refused the one case this cannot express —
        // a note about a task — so exactly one of these four is set, and it is the note's.
        return TaskItem.Create(
            followUp.Title, followUp.DueAt, nowUtc,
            followUp.TaskTypeId!.Value, followUp.AssigneeUserId!.Value, priority,
            description: null,
            partnerId: request.PartnerId,
            campaignId: request.CampaignId,
            projectId: request.ProjectId,
            contactId: request.ContactId,
            sourceNoteId: noteId);
    }

    /// <summary>The two stateful checks a follow-up adds, in the order and with the messages the task endpoint
    /// uses — a caller who gets one of these from either surface reads the same thing.</summary>
    private async Task<Result<NoteDto>?> VerifyFollowUpAsync(NoteFollowUpInput? followUp, CancellationToken ct)
    {
        if (followUp is null)
        {
            return null;
        }

        if (!await taskTypes.ExistsAsync(followUp.TaskTypeId!.Value, ct))
        {
            return Invalid(nameof(followUp.TaskTypeId), "The task type id does not exist.");
        }

        if (!await users.IsActiveUserAsync(followUp.AssigneeUserId!.Value, ct))
        {
            return Invalid(nameof(followUp.AssigneeUserId), "The assignee user id does not name an active user.");
        }

        return null;
    }

    /// <summary>Every attachment id must name a visible document. Normalised as the aggregate normalises it, so a
    /// duplicate can never count as a missing one.</summary>
    private async Task<Result<NoteDto>?> VerifyDocumentsAsync(IReadOnlyList<Guid>? documentIds, CancellationToken ct)
    {
        var ids = TagLinks.Normalize(documentIds);
        if (ids.Count == 0)
        {
            return null;
        }

        var found = await documents.ListByIdsAsync(ids, ct);
        return found.Count == ids.Count
            ? null
            : Invalid(nameof(CreateNoteCommand.DocumentIds), "One or more document ids do not exist.");
    }

    /// <summary>Exactly one owner is set — the validator guarantees it — so exactly one of these runs.</summary>
    private async Task<Result<NoteDto>?> VerifyOwnerAsync(CreateNoteCommand request, CancellationToken ct)
    {
        if (request.PartnerId is { } partnerId && !await partners.ExistsAsync(partnerId, ct))
        {
            return Invalid(nameof(request.PartnerId), "The partner id does not exist.");
        }

        if (request.CampaignId is { } campaignId && (await campaigns.ListByIdsAsync([campaignId], ct)).Count == 0)
        {
            return Invalid(nameof(request.CampaignId), "The campaign id does not exist.");
        }

        if (request.ProjectId is { } projectId && (await projects.ListByIdsAsync([projectId], ct)).Count == 0)
        {
            return Invalid(nameof(request.ProjectId), "The project id does not exist.");
        }

        if (request.ContactId is { } contactId && (await contacts.ListByIdsAsync([contactId], ct)).Count == 0)
        {
            return Invalid(nameof(request.ContactId), "The contact id does not exist.");
        }

        if (request.TaskId is { } taskId && (await tasks.ListByIdsAsync([taskId], ct)).Count == 0)
        {
            return Invalid(nameof(request.TaskId), "The task id does not exist.");
        }

        return null;
    }

    private static Result<NoteDto> Invalid(string identifier, string message) =>
        Result<NoteDto>.Invalid(new ValidationError { Identifier = identifier, ErrorMessage = message });
}
