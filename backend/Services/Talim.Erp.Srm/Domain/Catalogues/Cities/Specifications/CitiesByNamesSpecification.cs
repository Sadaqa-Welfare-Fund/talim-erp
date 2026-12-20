using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

/// <summary>
/// Finds the cities of one country whose (case-insensitive) names are in the given set — one lookup so a bulk
/// create can partition its payload into new vs already-existing. Scoped to the country because a name
/// already taken under a different country is not a collision.
/// </summary>
public sealed class CitiesByNamesSpecification : Specification<City>
{
    public CitiesByNamesSpecification(Guid countryId, IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(c => c.CountryId == countryId && normalized.Contains(c.Name.ToLower()));
    }
}
