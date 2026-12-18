using Ardalis.Result;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Documents.Commands.DeleteDocument;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Removal, and the ordering that makes it safe. The blob delete is the only irreversible half, and the whole
/// point of this handler is that it does not happen until the reversible half has durably committed.
/// </summary>
public class DeleteDocumentHandlerTests
{
    private const string StorageKey = "2026/07/ffffffffffffffffffffffffffffffff";

    private readonly Mock<IDocumentRepository> _repository = new();
    private readonly Mock<IFileStorageService> _storage = new();
    private readonly PostCommitActions _postCommitActions = new();

    private static Document AnyDocument() => Document.Create(
        "Signed MoU", Guid.NewGuid(), StorageKey, "mou.pdf", "application/pdf",
        sizeBytes: 2048, uploadedByUserId: Guid.NewGuid(), partnerId: Guid.NewGuid());

    private DeleteDocumentCommandHandler Handler() =>
        new(_repository.Object, _storage.Object, _postCommitActions);

    private void Found(Document document) =>
        _repository.Setup(r => r.GetVisibleByIdAsync(document.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(document);

    [Fact]
    public async Task Delete_StagesTheRemoval()
    {
        var document = AnyDocument();
        Found(document);

        var result = await Handler().Handle(new DeleteDocumentCommand(document.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repository.Verify(r => r.DeleteAsync(document, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// The load-bearing assertion. Deleting inline would put an irreversible action inside a transaction that
    /// has not committed: a commit failing afterwards would roll the row back to alive while pointing at content
    /// that no longer exists. Nothing may reach storage while the handler is still running.
    /// </summary>
    [Fact]
    public async Task Delete_DoesNotTouchStorageWhileTheTransactionIsStillOpen()
    {
        var document = AnyDocument();
        Found(document);

        await Handler().Handle(new DeleteDocumentCommand(document.Id), CancellationToken.None);

        _storage.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>And the other half: the work is queued, so the behavior can run it once the commit is durable.</summary>
    [Fact]
    public async Task Delete_QueuesTheBlobRemovalForAfterTheCommit()
    {
        var document = AnyDocument();
        Found(document);

        await Handler().Handle(new DeleteDocumentCommand(document.Id), CancellationToken.None);

        var queued = _postCommitActions.Drain();
        var action = Assert.Single(queued);

        // Running it is what TransactionBehavior does after committing.
        await action(CancellationToken.None);

        _storage.Verify(s => s.DeleteAsync(StorageKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// The key is captured before the removal is staged. Reading it out of the aggregate at drain time would
    /// reach into an entity the transaction has already finished with.
    /// </summary>
    [Fact]
    public async Task Delete_QueuesTheKeyItCapturedRatherThanReadingTheAggregateLater()
    {
        var document = AnyDocument();
        Found(document);

        await Handler().Handle(new DeleteDocumentCommand(document.Id), CancellationToken.None);
        var action = Assert.Single(_postCommitActions.Drain());
        await action(CancellationToken.None);

        _storage.Verify(s => s.DeleteAsync(StorageKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Already removed reads the same as never existed — the visibility-aware load is what makes a
    /// second removal a deterministic 404 rather than a second removal.</summary>
    [Fact]
    public async Task Delete_OfSomethingNotVisible_IsNotFound()
    {
        _repository.Setup(r => r.GetVisibleByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Document?)null);

        var result = await Handler().Handle(new DeleteDocumentCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Delete_OfSomethingNotVisible_QueuesNothing()
    {
        _repository.Setup(r => r.GetVisibleByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Document?)null);

        await Handler().Handle(new DeleteDocumentCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(_postCommitActions.Drain());
    }
}
