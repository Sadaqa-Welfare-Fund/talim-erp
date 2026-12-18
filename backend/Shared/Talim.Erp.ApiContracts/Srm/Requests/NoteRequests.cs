namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Writes a note. Exactly one of the five owner ids MUST be supplied — a note records something about
/// something, and one that names nothing is reachable from no screen that reads notes.
/// <para>
/// <strong>The author is absent on purpose.</strong> It is taken from the authenticated request, never named by
/// the caller: a client that could name the author could write in somebody else's name, and a note is
/// append-only, so nothing could correct it afterwards. The acting user is ambient on both sides of the
/// surface — there is no <c>RetractNoteRequest</c> either, the id being a route value.
/// </para>
/// <para>
/// There is no update counterpart. A note is append-only — correcting one means retracting it and writing
/// another.
/// </para>
/// <para>
/// <see cref="FollowUp"/> is the one field here that writes a second record. Supplying it creates a task
/// alongside the note, in the same transaction — see <see cref="CreateNoteFollowUpRequest"/>.
/// </para></summary>
public sealed record CreateNoteRequest(
    string Body,
    Guid? PartnerId = null,
    Guid? CampaignId = null,
    Guid? ProjectId = null,
    Guid? ContactId = null,
    Guid? TaskId = null,
    bool IsIncident = false,
    CreateNoteFollowUpRequest? FollowUp = null,
    IReadOnlyList<Guid>? TagIds = null,
    IReadOnlyList<Guid>? DocumentIds = null);

/// <summary>
/// The follow-up task a note write may ask for. Present means "create one"; absent means "do not".
/// <para>
/// <strong>One nested object rather than five optional fields on the request.</strong> Five would let a client
/// build a payload naming three of them — a request this endpoint refuses — and would make "is a follow-up
/// wanted?" something the server decides by counting rather than by looking.
/// </para>
/// <para>
/// <strong>No owner and no description.</strong> The task is about whatever the note is about, so its owner is
/// copied from the note; and the note IS the description, so the task carries a link to it instead of a copy of
/// its prose. Neither is expressible here, which is what stops the two records disagreeing.
/// </para>
/// <para>
/// A note whose owner is a <c>TaskId</c> cannot carry one: a task cannot own a task, so there is no owner to
/// pass on. That request is refused with a validation error.
/// </para></summary>
/// <param name="Title">What needs doing — required, at most 200 characters.</param>
/// <param name="DueAt">When it is due; date and time in one timestamp.</param>
/// <param name="TaskTypeId">Required, from the task type catalogue.</param>
/// <param name="AssigneeUserId">Required, and must name an active user.</param>
/// <param name="Priority">Optional. Absent means <c>Medium</c>, exactly as on the task endpoint — the server
/// never infers it from <see cref="CreateNoteRequest.IsIncident"/>.</param>
public sealed record CreateNoteFollowUpRequest(
    string Title,
    DateTimeOffset DueAt,
    Guid? TaskTypeId = null,
    Guid? AssigneeUserId = null,
    string? Priority = null);
