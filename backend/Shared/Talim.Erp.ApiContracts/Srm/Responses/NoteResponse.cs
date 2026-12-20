namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A task referenced from somewhere else — its id and its title. Declared beside its consumer, the
/// way <c>ProjectRefResponse</c> is declared beside the task response that first needed it.</summary>
public sealed record TaskRefResponse(Guid Id, string Name);

/// <summary>A note as the API returns it — from the create and from every row of the list, which is the same
/// shape because the list returns the note whole.
/// <para>
/// The retraction columns are absent on purpose. A retracted note is never returned, so <c>deletedOnUtc</c>
/// would have no reader, and <c>deletedBy</c> would answer a question with no information in it: only the
/// author may retract, so the answer is always the author.
/// </para></summary>
/// <param name="Task">The note's OWNER when it has one — <em>this note is about that task</em>. The other
/// direction is <paramref name="FollowUp"/>; the two are easy to confuse and never mean the same thing.</param>
/// <param name="IsIncident">Whether the note describes something that went wrong.</param>
/// <param name="FollowUpRequired">What the note recorded when it was written. True with <paramref name="FollowUp"/>
/// null is a real state — see <see cref="NoteFollowUpResponse"/>.</param>
/// <param name="FollowUp">The task this note caused, when one exists.</param>
public sealed record NoteResponse(
    Guid Id,
    string Body,
    UserRefResponse Author,
    PartnerRefResponse? Partner,
    CampaignRefResponse? Campaign,
    ProjectRefResponse? Project,
    ContactRefResponse? Contact,
    TaskRefResponse? Task,
    bool IsIncident,
    bool FollowUpRequired,
    NoteFollowUpResponse? FollowUp,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    IReadOnlyCollection<CatalogueItemResponse> Tags,
    IReadOnlyCollection<NoteAttachmentResponse> Documents);

/// <summary>A document attached to a note: what a chip needs to render and download it. Empty on the note when
/// the caller holds no document permission.</summary>
public sealed record NoteAttachmentResponse(
    Guid Id,
    string Title,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    CatalogueItemResponse DocumentType);

/// <summary>
/// The task a note caused: id, title and status.
/// <para>
/// Carries a status where <see cref="TaskRefResponse"/> does not, and that is the point of it — a reader asking
/// "was this followed up?" is asking whether the follow-up is still outstanding, which an id and a title cannot
/// answer.
/// </para>
/// <para>
/// <strong>Null does not mean no follow-up was wanted.</strong> A note reports <c>followUpRequired: true</c>
/// with this null when the task it caused is no longer there. The flag is what the note said at the time; this
/// is what exists now. Do not treat one as derivable from the other.
/// </para></summary>
public sealed record NoteFollowUpResponse(Guid Id, string Title, CatalogueItemResponse Status);
