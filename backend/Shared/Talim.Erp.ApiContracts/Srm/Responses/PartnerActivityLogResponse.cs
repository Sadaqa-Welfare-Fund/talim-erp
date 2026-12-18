namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>One row of a partner's activity timeline as the API returns it. <c>Action</c> is the machine-readable
/// code the UI can localize from; <c>Description</c> is the stored human text; <c>OccurredOnUtc</c> is when the
/// event happened.
/// <para>
/// <c>Actor</c> is who did the thing; <c>CreatedBy</c> is who wrote the row. Both are kept, the way
/// <c>NoteResponse</c> keeps <c>Author</c> beside its stamp and <c>DocumentResponse</c> keeps <c>UploadedBy</c>
/// beside its own — the two questions are distinct even where, as here, the answer is the same user, a log row
/// being written by the caller whose transition raised it. <c>Actor</c> is resolved from the stamp for the
/// whole page in one lookup, and is <c>null</c> when the row has no attributable writer.
/// </para></summary>
public sealed record PartnerActivityLogResponse(
    Guid Id,
    string Action,
    string Description,
    DateTimeOffset OccurredOnUtc,
    UserRefResponse? Actor,
    string? CreatedBy);
