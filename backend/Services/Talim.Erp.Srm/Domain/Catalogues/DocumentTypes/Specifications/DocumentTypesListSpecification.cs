using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

/// <summary>Ordered list of document types, optionally filtered to active only. Read-only projection.
/// <para>
/// The active filter is what lets an editor offer only current types while a reader still resolves a retired
/// one — a document filed years ago keeps naming the type it was filed under.
/// </para></summary>
public sealed class DocumentTypesListSpecification : Specification<DocumentType>
{
    public DocumentTypesListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(d => d.IsActive);
        }

        Query
            .OrderBy(d => d.Name)
            .AsNoTracking();
    }
}
