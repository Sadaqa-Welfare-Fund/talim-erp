using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IDocumentTypeRepository : IRepository<DocumentType>, IReadRepository<DocumentType>
{
    /// <summary>True when the supplied id exists in the DocumentTypes catalogue. A document names exactly one
    /// type, so this is a single-id check rather than the set check the multi-valued catalogues carry.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The document-type rows for the supplied ids, in one lookup — one query per page of documents,
    /// never one per row. Does **not** filter by <c>IsActive</c>: a document filed under a since-retired type
    /// must still read back with that type's name.</summary>
    Task<IReadOnlyList<DocumentType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
