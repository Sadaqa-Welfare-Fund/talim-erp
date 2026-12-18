namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A document as a response carries it. The type, the uploader and the one owner reference that is set
/// all travel as { id, name } — an id alone cannot be displayed.
/// <para>
/// <strong><c>StorageKey</c> is absent, and its absence is the point.</strong> Downloads address a document by
/// its own id and the repository resolves the key server-side; a key that reached a client would turn every
/// download route into a path this module had to defend. There is no DTO, no response and no route that carries
/// it.
/// </para>
/// <para>
/// There is no separate list-item DTO. A document is small — a title, a description, one reference each to type,
/// owner and uploader, and the file's own metadata — so the list returns it whole, the way notes do. What the
/// list does not return is the content; that is a separate endpoint, because bytes are not a JSON field.
/// </para>
/// <para>
/// <c>IsDeleted</c>, <c>DeletedOnUtc</c> and <c>DeletedBy</c> are absent because a removed document is never
/// returned: the fields would have no reader.
/// </para>
/// <para>
/// <c>Notes</c> are the visible notes the document is attached to, newest first — empty when the caller holds no
/// note permission.
/// </para></summary>
public sealed record DocumentDto(
    Guid Id,
    string Title,
    string? Description,
    CatalogueRefDto DocumentType,
    UserRefDto UploadedBy,
    PartnerRefDto? Partner,
    CampaignRefDto? Campaign,
    ProjectRefDto? Project,
    ContactRefDto? Contact,
    TaskRefDto? Task,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy,
    IReadOnlyCollection<CatalogueRefDto> Tags,
    IReadOnlyCollection<DocumentNoteDto> Notes);
