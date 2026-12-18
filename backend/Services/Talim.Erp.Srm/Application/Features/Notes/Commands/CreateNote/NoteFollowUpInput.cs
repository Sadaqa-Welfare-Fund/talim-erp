namespace Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;

/// <summary>
/// The follow-up a note write may ask for: everything a task needs that the note does not already answer.
/// <para>
/// <strong>One nullable object, not five nullable fields on the command.</strong> Five would describe payloads
/// this endpoint refuses — three named and two absent — and would make "is a follow-up being requested?" a
/// question with no single answer, decided by counting. Here presence is one check and the fields inside are
/// unconditionally required, so a partial request fails as a missing field rather than as an ambiguous shape.
/// </para>
/// <para>
/// <strong>No owner.</strong> The task is about whatever the note is about, so the owner is copied from the note
/// rather than named again. Two records that could disagree about their subject is the failure this avoids, and
/// it is also one fewer decision on a form whose answer is already known.
/// </para>
/// <para>
/// <strong>No description.</strong> The note is the description. The task carries <c>SourceNoteId</c> instead,
/// so the prose lives in one place and a retraction cannot leave a stale copy behind on the task.
/// </para>
/// <para>
/// The three ids are nullable for the reason <c>CreateTaskCommand</c>'s are: a missing id and an all-zeroes id
/// are the same mistake, and the validator reports both as one readable failure rather than letting a default
/// through to a foreign key.
/// </para>
/// </summary>
/// <param name="Title">What needs doing. Bounded at <c>TaskItem.MaxTitleLength</c>.</param>
/// <param name="DueAt">When it is due, date and time in one value — the legacy's `followUpDate` and
/// `followUpTime` as the single timestamp a task actually stores.</param>
/// <param name="TaskTypeId">The catalogue entry, the legacy's `followUpType` given a real home.</param>
/// <param name="AssigneeUserId">Who will chase it. Verified to name an active user, like the author.</param>
/// <param name="Priority">Optional, defaulted exactly as <c>CreateTaskCommand.Priority</c> is — absent means
/// <c>Medium</c>. Never derived from the note's incident flag; see the handler.</param>
public sealed record NoteFollowUpInput(
    string Title,
    DateTimeOffset DueAt,
    Guid? TaskTypeId,
    Guid? AssigneeUserId,
    string? Priority = null);
