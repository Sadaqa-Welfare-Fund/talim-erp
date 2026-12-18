using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Contracts.Persistence;

namespace Talim.Erp.Srm.Application.Features.Documents.Queries.DownloadDocument;

/// <summary>
/// Resolves a document to its stored bytes: row first, then storage.
/// <para>
/// The row lookup goes through the visibility-aware read, so a removed document is a not-found here rather than
/// a download of content that no longer has a record. That also closes the window between a removal committing
/// and its post-commit blob delete running — during it the bytes still exist, and this is what keeps them
/// unreachable.
/// </para>
/// <para>
/// A row whose bytes are missing is also a not-found, not a fault. It is a broken link — the reverse of the
/// orphan the upload path can leave — and the honest answer to "give me this content" is that there is none.
/// Storage reports it by returning null rather than raising, precisely so this does not have to catch.
/// </para>
/// </summary>
public sealed class DownloadDocumentQueryHandler(
    IDocumentRepository repository,
    IFileStorageService storage) : IRequestHandler<DownloadDocumentQuery, Result<DocumentContent>>
{
    public async ValueTask<Result<DocumentContent>> Handle(DownloadDocumentQuery request, CancellationToken ct)
    {
        var document = await repository.GetVisibleByIdAsync(request.Id, ct);
        if (document is null)
        {
            return Result<DocumentContent>.NotFound($"Document with ID {request.Id} not found.");
        }

        var stored = await storage.DownloadAsync(document.StorageKey, ct);
        if (stored is null)
        {
            return Result<DocumentContent>.NotFound($"Content for document with ID {request.Id} is unavailable.");
        }

        // The content type comes from the row, not from storage. Both hold it and they agree, but the row's is
        // the one this module sniffed and committed to — storage's is a copy it was handed. Preferring the row
        // keeps a single source of truth for what a document IS.
        return Result<DocumentContent>.Success(
            new DocumentContent(stored.Content, document.ContentType, document.OriginalFileName));
    }
}
