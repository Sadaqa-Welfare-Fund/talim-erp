using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IDocumentRepository : IRepository<Document>, IReadRepository<Document>
{
    /// <summary>
    /// Loads a document by its id, or <c>null</c> when there is no such document — including when it has been
    /// removed, a removed document being one that no longer exists as far as any read is concerned.
    /// <para>
    /// Deliberately not the inherited <c>GetByIdAsync</c>, and deliberately not named like it: that one resolves
    /// to EF's <c>FindAsync</c>, a primary-key lookup that consults the change tracker before it queries, so
    /// whether a removed document comes back from it is a property of the persistence framework rather than a
    /// decision this module made. This goes through <c>DocumentByIdSpecification</c> — a plain LINQ query, so
    /// the global soft-delete filter applies. The name says which of the two you are getting, the same way
    /// <c>INoteRepository.GetVisibleByIdAsync</c> does.
    /// </para>
    /// </summary>
    Task<Document?> GetVisibleByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The visible documents among <paramref name="ids"/> — a removed or unknown id is simply absent.
    /// Used by the note write path (existence check) and the note read (attachment resolution).</summary>
    Task<IReadOnlyList<Document>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Every document statistic in one call: the visible total and size sum, the three partitions, and the count
    /// of deleted documents.
    /// <para>
    /// One method rather than one per axis, as every other module's statistics are. Takes no filter because
    /// document statistics take no parameters.
    /// </para>
    /// <para>
    /// The deleted count is the <b>only</b> read in this module that steps outside the global soft-delete filter,
    /// and it stays inside this method for that reason. It is reported beside the total, never inside it, and it
    /// contributes nothing to the size sum: a deleted document still occupies storage, but this describes the
    /// library a caller can browse rather than what it costs to keep.
    /// </para>
    /// </summary>
    Task<DocumentStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken);
}
