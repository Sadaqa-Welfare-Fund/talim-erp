using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

/// <summary>Finds the countries whose (case-insensitive) names are in the given set — a single lookup
/// so a bulk create can partition its payload into new vs already-existing without an N+1 of queries.</summary>
public sealed class CountriesByNamesSpecification : Specification<Country>
{
    public CountriesByNamesSpecification(IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(c => normalized.Contains(c.Name.ToLower()));
    }
}
