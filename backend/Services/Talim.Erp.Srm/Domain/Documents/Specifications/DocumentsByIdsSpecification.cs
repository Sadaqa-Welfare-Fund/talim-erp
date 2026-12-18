using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Domain.Documents.Specifications;

/// <summary>
/// Matches the documents whose ids are in the given set — one lookup so a note write can verify its attachment
/// ids exist, and so a note read can resolve them. Criteria-only, like <c>PartnersByIdsSpecification</c>: neither
/// caller uses the tag links. The global soft-delete filter applies, so a removed document is not found.
/// </summary>
public sealed class DocumentsByIdsSpecification : Specification<Document>
{
    public DocumentsByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(d => set.Contains(d.Id));
    }
}
