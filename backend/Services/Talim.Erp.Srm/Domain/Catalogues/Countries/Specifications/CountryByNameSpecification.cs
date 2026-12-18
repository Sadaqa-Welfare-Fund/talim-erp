using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

/// <summary>Finds a country by name (case-insensitive), so the application layer can enforce the
/// unique-name invariant on update before persisting.</summary>
public sealed class CountryByNameSpecification : Specification<Country>
{
    public CountryByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(c => c.Name.ToLower() == normalized);
    }
}
