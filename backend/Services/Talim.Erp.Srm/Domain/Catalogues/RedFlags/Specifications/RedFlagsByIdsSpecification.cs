using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

/// <summary>Loads the red flags whose ids are in the given set — one lookup so a partner write can verify
/// every referenced red-flag id exists.</summary>
public sealed class RedFlagsByIdsSpecification : Specification<RedFlag>
{
    public RedFlagsByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(f => set.Contains(f.Id));
    }
}
