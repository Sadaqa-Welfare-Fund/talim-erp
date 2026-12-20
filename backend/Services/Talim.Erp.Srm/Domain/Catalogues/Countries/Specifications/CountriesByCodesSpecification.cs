using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

/// <summary>Finds the countries whose codes are in the given set — so a create/update can reject a code
/// that already belongs to a different country.</summary>
public sealed class CountriesByCodesSpecification : Specification<Country>
{
    public CountriesByCodesSpecification(IEnumerable<string> codes)
    {
        var set = codes.Select(c => (c ?? string.Empty).Trim().ToUpper()).Where(c => c.Length > 0).ToHashSet();
        Query.Where(t => set.Contains(t.Code.ToUpper()));
    }
}
