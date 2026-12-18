using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

/// <summary>Finds the document types whose (case-insensitive) names are in the given set — one lookup so a bulk
/// create can partition its payload into new vs already-existing.</summary>
public sealed class DocumentTypesByNamesSpecification : Specification<DocumentType>
{
    public DocumentTypesByNamesSpecification(IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(d => normalized.Contains(d.Name.ToLower()));
    }
}
