namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A document as the API returns it — from the upload, from the metadata edit, and from every row of
/// the list, which is the same shape because the list returns the document whole.
/// <para>
/// <strong>The storage key is absent, and its absence is load-bearing.</strong> Content is fetched by the
/// document's own id; a key that reached a client would turn the download into a path this module had to parse
/// and defend. Nothing here, and nothing in any route, carries it.
/// </para>
/// <para>
/// The removal columns are absent for the same reason a note's are: a removed document is never returned, so
/// they would have no reader.
/// </para></summary>
public sealed record DocumentResponse(
    Guid Id,
    string Title,
    string? Description,
    CatalogueItemResponse DocumentType,
    UserRefResponse UploadedBy,
    PartnerRefResponse? Partner,
    CampaignRefResponse? Campaign,
    ProjectRefResponse? Project,
    ContactRefResponse? Contact,
    TaskRefResponse? Task,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueItemResponse> Tags,
    IReadOnlyCollection<DocumentNoteResponse> Notes);

/// <summary>A note the document is attached to: author, time, body and tags. Newest first; empty when the caller
/// holds no note permission.</summary>
public sealed record DocumentNoteResponse(
    Guid Id,
    string Body,
    UserRefResponse Author,
    DateTimeOffset CreatedOnUtc,
    IReadOnlyCollection<CatalogueItemResponse> Tags);
