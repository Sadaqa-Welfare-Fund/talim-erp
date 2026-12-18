using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

/// <summary>
/// Finds a city by name (case-insensitive) <em>within one country</em>, for the unique-name check on update.
/// It takes the country id deliberately, and there is no name-only counterpart: uniqueness here is composite,
/// so a name on its own does not identify a city, and a name-only lookup would report a collision against
/// another country's city that is allowed to exist.
/// </summary>
public sealed class CityByNameSpecification : Specification<City>
{
    public CityByNameSpecification(Guid countryId, string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(c => c.CountryId == countryId && c.Name.ToLower() == normalized);
    }
}
