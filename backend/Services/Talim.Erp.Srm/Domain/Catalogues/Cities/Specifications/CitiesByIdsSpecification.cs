using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

/// <summary>Finds the cities whose ids are in the given set — one lookup so a page of contacts, partners or
/// projects can name every referenced city. Filters on nothing else: a retired city must still come back with
/// its name for the rows that already reference it.</summary>
public sealed class CitiesByIdsSpecification : Specification<City>
{
    public CitiesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var distinct = ids.Distinct().ToHashSet();
        Query.Where(c => distinct.Contains(c.Id)).AsNoTracking();
    }
}
