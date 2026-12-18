using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;

/// <summary>Writes a note. There is no update counterpart — a note is append-only, and correcting one means
/// retracting it and writing another.
/// <para>
/// <see cref="AuthorUserId"/> is not a payload field. The endpoint fills it from
/// <c>ICurrentUserContext.LocalUserId</c>, the same arrangement <c>UploadDocumentCommand.UploadedByUserId</c>
/// uses: the author stays on the command so this handler's tests can inject an actor, rather than the handler
/// reaching for an ambient one. Nullable because an authenticated caller with no mirrored local user resolves
/// to nothing — the validator names that failure instead of letting it through.
/// </para>
/// <para>
/// <see cref="FollowUp"/> makes this the one write in the module that creates <strong>two</strong> aggregates.
/// It stays a single command rather than the note write dispatching a task command: both aggregates live in
/// <c>SrmDbContext</c>, so <c>ITransactional</c> already commits them together, and nesting a command inside a
/// command would run the pipeline behaviours twice and open a transaction inside the one this already owns.
/// Both aggregates mint their own id at construction, so neither has to be saved before the other can name it —
/// which is what makes the ordering a non-problem rather than something to sequence around.
/// </para></summary>
public sealed record CreateNoteCommand(
    string Body,
    Guid? AuthorUserId,
    Guid? PartnerId = null,
    Guid? CampaignId = null,
    Guid? ProjectId = null,
    Guid? ContactId = null,
    Guid? TaskId = null,
    bool IsIncident = false,
    NoteFollowUpInput? FollowUp = null,
    IReadOnlyList<Guid>? TagIds = null,
    IReadOnlyList<Guid>? DocumentIds = null) : IRequest<Result<NoteDto>>, ITransactional;
