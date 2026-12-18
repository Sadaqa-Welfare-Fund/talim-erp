using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;

/// <summary>Loads the partner types whose ids are in the given set — so a partner write can verify the
/// referenced partner type id exists.</summary>
public sealed class PartnerTypesByIdsSpecification : Specification<PartnerType>
{
    public PartnerTypesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
