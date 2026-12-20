using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

/// <summary>Finds a document type by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class DocumentTypeByNameSpecification : Specification<DocumentType>
{
    public DocumentTypeByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(d => d.Name.ToLower() == normalized);
    }
}
