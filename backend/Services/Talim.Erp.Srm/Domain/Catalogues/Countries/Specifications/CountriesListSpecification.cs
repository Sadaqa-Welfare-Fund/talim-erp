using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

/// <summary>Ordered list of countries, optionally filtered to active only. Read-only projection —
/// the result is mapped to a DTO and never mutated, so change tracking is skipped.</summary>
public sealed class CountriesListSpecification : Specification<Country>
{
    public CountriesListSpecification(bool? activeOnly)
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
