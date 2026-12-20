using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

/// <summary>Loads the countries whose ids are in the given set — one lookup so a partner write can verify
/// every referenced country id exists.</summary>
public sealed class CountriesByIdsSpecification : Specification<Country>
{
    public CountriesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(c => set.Contains(c.Id));
    }
}
