using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

/// <summary>Loads the document types whose ids are in the given set — one lookup so a document write can verify
/// its referenced type exists, and so a page of documents resolves its type names in a single query.</summary>
public sealed class DocumentTypesByIdsSpecification : Specification<DocumentType>
{
    public DocumentTypesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(d => set.Contains(d.Id));
    }
}
