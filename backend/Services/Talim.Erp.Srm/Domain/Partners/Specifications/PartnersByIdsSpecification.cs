using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Domain.Partners.Specifications;

/// <summary>
/// Matches the partners whose ids are in the given set — one lookup so a write referencing a partner can
/// verify the id exists.
/// <para>
/// Deliberately criteria-only, unlike <see cref="PartnerByIdSpecification"/>: an existence check has no use
/// for the catalogue links, and loading them to count a row would be work whose result is discarded.
/// </para>
/// </summary>
public sealed class PartnersByIdsSpecification : Specification<Partner>
{
    public PartnersByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(p => set.Contains(p.Id));
    }
}
