using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

/// <summary>Loads the currencies whose ids are in the given set — so a campaign write can verify the
/// referenced currency id exists.</summary>
public sealed class CurrenciesByIdsSpecification : Specification<Currency>
{
    public CurrenciesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
