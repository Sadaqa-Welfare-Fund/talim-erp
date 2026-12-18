using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface INoteRepository : IRepository<Note>, IReadRepository<Note>
{
    /// <summary>
    /// Loads a note by its id, or <c>null</c> when there is no such note — including when it has been
    /// retracted, a retracted note being one that no longer exists as far as any read is concerned.
    /// <para>
    /// Deliberately not the inherited <c>GetByIdAsync</c>, and deliberately not named like it: that one
    /// resolves to EF's <c>FindAsync</c>, a primary-key lookup that consults the change tracker before it
    /// queries, so whether a retracted note comes back from it is a property of the persistence framework
    /// rather than a decision this module made. This goes through <c>NoteByIdSpecification</c> — a plain LINQ
    /// query, so the global soft-delete filter applies. The name says which of the two you are getting, the
    /// same way <c>ITaskRepository.GetWithTagsAsync</c> does.
    /// </para>
    /// </summary>
    Task<Note?> GetVisibleByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The visible notes attached to any of <paramref name="documentIds"/>, newest first, with their tags
    /// and links loaded — one query for a page of documents. A retracted note is not returned.</summary>
    Task<IReadOnlyList<Note>> ListByDocumentIdsAsync(
        IReadOnlyCollection<Guid> documentIds, CancellationToken cancellationToken);

    /// <summary>
    /// Both note statistics in one call: the visible total with its owner-kind partition, and the count of
    /// retracted notes.
    /// <para>
    /// One method rather than two, as every other module's statistics are — the number of queries behind it stays
    /// an implementation detail. Takes no filter because note statistics take no parameters.
    /// </para>
    /// <para>
    /// The retracted count is the <b>only</b> read in this module that steps outside the global soft-delete
    /// filter, and it stays inside this method for that reason: an exception with one home is a documented
    /// decision, whereas the same call scattered across handlers is a habit. It is reported beside the total,
    /// never inside it.
    /// </para>
    /// </summary>
    Task<NoteStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken);
}
