using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;

/// <summary>
/// Replaces a document's describing fields.
/// <para>
/// The file and the owner are absent from this command on purpose, not by omission. The bytes are frozen at
/// upload — a new file is a new document — and re-filing a document against a different owner would change what
/// it is a record of. Both would need their own operation with their own reasoning; neither has one.
/// </para>
/// </summary>
public sealed record UpdateDocumentMetadataCommand(
    Guid Id,
    string Title,
    Guid? DocumentTypeId,
    string? Description = null,
    IReadOnlyList<Guid>? TagIds = null,
    bool IncludeNotes = false) : IRequest<Result<DocumentDto>>, ITransactional;
