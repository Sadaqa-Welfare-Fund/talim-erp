namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>One row of a campaign's activity timeline as the API returns it. <c>Action</c> is the machine-readable
/// code the UI can localize from; <c>Description</c> is the stored human text; <c>OccurredOnUtc</c> is when the
/// event happened.
/// <para>
/// <c>Actor</c> is who did the thing; <c>CreatedBy</c> is who wrote the row. Both are kept, the way
/// <c>NoteResponse</c> keeps <c>Author</c> beside its stamp — the two questions are distinct even where, as
/// here, the answer is the same user. <c>Actor</c> is resolved from the stamp for the whole page in one lookup,
/// and is <c>null</c> when the row has no attributable writer.
/// </para></summary>
public sealed record CampaignActivityLogResponse(
    Guid Id,
    string Action,
    string Description,
    DateTimeOffset OccurredOnUtc,
    UserRefResponse? Actor,
    string? CreatedBy);
