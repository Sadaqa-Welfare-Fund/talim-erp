namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// Replaces a document's describing fields.
/// <para>
/// There is no file here, and no owner. The bytes are frozen at upload — replacing them means uploading a new
/// document — and the owner a document is filed against is what the record is <em>about</em>, so changing it
/// would change what the document is rather than how it is described. Both absences are deliberate.
/// </para>
/// <para>
/// The upload request is not in this file: it carries an <c>IFormFile</c>, which needs an ASP.NET Core reference
/// this shared contracts project does not have, so it lives beside its endpoint.
/// </para>
/// <para>
/// <c>TagIds</c> replaces the tags too — omitted clears them. At most 50; a retired tag the document already
/// carries may be kept, never newly added.
/// </para>
/// </summary>
public sealed record UpdateDocumentMetadataRequest(
    string Title,
    Guid? DocumentTypeId,
    string? Description = null,
    IReadOnlyList<Guid>? TagIds = null);
