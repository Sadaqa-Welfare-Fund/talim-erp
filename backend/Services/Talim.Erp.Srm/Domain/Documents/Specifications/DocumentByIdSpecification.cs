using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Domain.Documents.Specifications;

/// <summary>
/// Loads one document by id through a plain LINQ query, so the global soft-delete filter applies to it.
/// <para>
/// Deliberately a specification rather than the inherited key lookup: <c>GetByIdAsync</c> resolves to EF's
/// <c>FindAsync</c>, which consults the change tracker before it queries, so whether a removed document comes
/// back from it is a property of the persistence framework rather than a decision this module made. A query is
/// the one shape where the filter applies, always.
/// </para>
/// <para>
/// What that buys: downloading, editing or removing an already-removed document is a deterministic <c>404</c>,
/// because a removed document does not exist as far as any read is concerned. It also means the download path
/// cannot resolve a storage key for a document that no longer reads — the bytes stay unreachable even in the
/// window before they are deleted.
/// </para>
/// </summary>
public sealed class DocumentByIdSpecification : Specification<Document>, ISingleResultSpecification<Document>
{
    public DocumentByIdSpecification(Guid id) =>
        Query.Where(d => d.Id == id)
            // The tags are the one collection, and the metadata edit replaces them by diff: a document loaded
            // without them would re-insert every kept tag (a duplicate key) and fail rule A on a retired tag it
            // already carries. Removal loads them too, harmlessly — the mapping is ClientNoAction, so a soft
            // delete never cascades into the links. Ardalis' Include, so the Domain names no EF type.
            .Include(d => d.Tags);
}
