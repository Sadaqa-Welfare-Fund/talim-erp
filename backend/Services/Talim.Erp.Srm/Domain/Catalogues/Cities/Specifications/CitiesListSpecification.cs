using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

/// <summary>
/// Ordered list of one country's cities, optionally active only. Read-only projection. Unlike the flat
/// catalogues' lists the country scope is NOT optional — cities scale with their parents and "every city of
/// every country" is never a useful browsing page (the validator refuses a list without a country; this
/// specification states the same rule by having no country-less constructor). The one unscoped read is the
/// directory's grouped projection, which is <see cref="AllCitiesSpecification"/>, not a relaxation of this
/// one. Ordering by name is enough: the caller brought the country, so there is no group order to impose.
/// </summary>
public sealed class CitiesListSpecification : Specification<City>
{
    public CitiesListSpecification(Guid countryId, bool? activeOnly)
    {
        Query.Where(c => c.CountryId == countryId);

        if (activeOnly == true)
        {
            Query.Where(c => c.IsActive);
        }

        Query
            .OrderBy(c => c.Name)
            .AsNoTracking();
    }
}
