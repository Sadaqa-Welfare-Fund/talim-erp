namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A note as a response carries it. The author travels as { id, name }, and so does the one owner
/// reference that is set — both cross-aggregate, both named for the same reason: an id alone cannot be
/// displayed.
/// <para>
/// There is no <c>NoteListItemDto</c> beside this one, and the omission is deliberate. Every other SRM
/// aggregate splits its full DTO from its list row because the full one costs something the list does not need
/// — a task's block paperwork, a project's money context, a partner's catalogue joins. A note is a body, an
/// author, one reference and its timestamps; there is nothing to leave out, so the list returns it whole and
/// there is no <c>GET /{id}</c> for a second surface to duplicate.
/// </para>
/// <para>
/// <c>IsDeleted</c>, <c>DeletedOnUtc</c> and <c>DeletedBy</c> are absent because a retracted note is never
/// returned: the fields would have no reader. Who retracted a note is not a question the API answers — only
/// the author may retract, so the answer would always be the author.
/// </para></summary>
/// <param name="Task">The note's OWNER, when it is one — "this note is about that task". Not to be confused
/// with <paramref name="FollowUp"/>, which points the other way.</param>
/// <param name="IsIncident">Whether the note describes something that went wrong. Returned, never filtered on.</param>
/// <param name="FollowUpRequired">Whether writing the note called for someone to chase it. What the note
/// recorded at the time, which is why it can be true with <paramref name="FollowUp"/> null.</param>
/// <param name="FollowUp">The task the note caused — "that task follows up on this note". Null when none
/// exists, whatever <paramref name="FollowUpRequired"/> says.</param>
/// <param name="Tags">The tags the note was written with, retired ones included. Fixed at creation, like the
/// rest of the note.</param>
/// <param name="Documents">The documents the note was written with, in the order they were attached. Empty when
/// it has none, when the caller holds no document permission, or when every one was since removed.</param>
public sealed record NoteDto(
    Guid Id,
    string Body,
    UserRefDto Author,
    PartnerRefDto? Partner,
    CampaignRefDto? Campaign,
    ProjectRefDto? Project,
    ContactRefDto? Contact,
    TaskRefDto? Task,
    bool IsIncident,
    bool FollowUpRequired,
    NoteFollowUpDto? FollowUp,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    IReadOnlyCollection<CatalogueRefDto> Tags,
    IReadOnlyCollection<NoteAttachmentDto> Documents);
