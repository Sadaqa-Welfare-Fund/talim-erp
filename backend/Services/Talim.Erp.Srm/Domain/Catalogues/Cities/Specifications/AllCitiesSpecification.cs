using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

/// <summary>
/// Every country's cities in one ordered read — the projection behind the catalogue directory's `city` key,
/// which serves the whole dependent picker's data in a single opt-in fetch (each item carries its country as
/// the parent, and the client groups). This is deliberately NOT a page for browsing: the admin list stays
/// country-scoped (<see cref="CitiesListSpecification"/>), and this specification exists only for the
/// directory's grouped-client-side projection. Name order within the flat list is enough — the client regroups
/// by country before display.
/// </summary>
public sealed class AllCitiesSpecification : Specification<City>
{
    public AllCitiesSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(c => c.IsActive);
        }

        Query
            .OrderBy(c => c.Name)
            .AsNoTracking();
    }
}
