using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;

/// <summary>
/// Uploads one document. There is no update counterpart for the file — the bytes are frozen at upload, and a
/// new file is a new document; <c>UpdateDocumentMetadataCommand</c> covers the describing fields.
/// <para>
/// <paramref name="Content"/> is a stream the <em>endpoint</em> owns and has already copied out of the request:
/// the handler sniffs it, which seeks, and ASP.NET Core's buffered multipart stream throws when seeked after
/// being read. It must be seekable and independently positioned by the time it arrives here.
/// </para>
/// <para>
/// <paramref name="UploadedByUserId"/> comes from the authenticated request, never from the payload. A client
/// that could name the uploader could file a document in somebody else's name — and the list filters by it.
/// </para>
/// </summary>
public sealed record UploadDocumentCommand(
    Stream Content,
    string OriginalFileName,
    long SizeBytes,
    string Title,
    Guid? DocumentTypeId,
    Guid? UploadedByUserId,
    string? Description = null,
    Guid? PartnerId = null,
    Guid? CampaignId = null,
    Guid? ProjectId = null,
    Guid? ContactId = null,
    Guid? TaskId = null,
    IReadOnlyList<Guid>? TagIds = null) : IRequest<Result<DocumentDto>>, ITransactional;
