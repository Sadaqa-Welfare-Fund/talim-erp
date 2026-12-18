using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Contracts.Persistence;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.DeleteDocument;

/// <summary>
/// Removes a document and, afterwards, the bytes behind it.
/// <para>
/// <strong>The blob delete is enqueued, not awaited here.</strong> Deleting inline would put an irreversible
/// action inside a transaction that has not committed: if the commit then failed, the row would roll back to
/// alive while pointing at content that no longer exists — a document that lists and 404s on download, with no
/// way back. <see cref="IPostCommitActions"/> runs the delete only once the transaction has durably committed,
/// so the two stores can only disagree in the harmless direction (bytes still present, no row referencing them).
/// </para>
/// <para>
/// This is the mirror image of the upload path, and the only one of the two that can be closed. On upload the
/// bytes must exist before the row can reference them, so a commit failure there leaves an orphaned blob that no
/// compensating catch can reach — accepted, because it costs storage rather than correctness. The codebase this
/// module draws from documents the same gap on <em>this</em> side too and leaves it open, having no post-commit
/// mechanism to close it with.
/// </para>
/// </summary>
public sealed class DeleteDocumentCommandHandler(
    IDocumentRepository repository,
    IFileStorageService storage,
    IPostCommitActions postCommitActions) : IRequestHandler<DeleteDocumentCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteDocumentCommand request, CancellationToken ct)
    {
        var document = await repository.GetVisibleByIdAsync(request.Id, ct);
        if (document is null)
        {
            // Already removed reads the same as never existed — a removed document does not exist as far as any
            // read is concerned, so removing one twice is a deterministic 404 rather than a second removal.
            return Result.NotFound($"Document with ID {request.Id} not found.");
        }

        // Captured before the delete is staged: after the transaction commits the aggregate is no longer
        // something this closure should be reaching into.
        var storageKey = document.StorageKey;

        await repository.DeleteAsync(document, ct);

        // CancellationToken.None on purpose: the request may well be over by the time this runs, and the bytes
        // still need to go. A cancelled cleanup would leak them for exactly the reason the enqueue exists.
        postCommitActions.Enqueue(_ => storage.DeleteAsync(storageKey, CancellationToken.None));

        return Result.Success();
    }
}
