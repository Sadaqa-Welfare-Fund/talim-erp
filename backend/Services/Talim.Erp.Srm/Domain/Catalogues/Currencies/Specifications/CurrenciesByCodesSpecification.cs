using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

/// <summary>Finds the currencies whose codes are in the given set — one lookup so a bulk create can partition
/// its payload into new vs already-existing (by code, the natural key).</summary>
public sealed class CurrenciesByCodesSpecification : Specification<Currency>
{
    public CurrenciesByCodesSpecification(IEnumerable<string> codes)
    {
        var normalized = codes
            .Select(c => (c ?? string.Empty).Trim().ToUpper())
            .Where(c => c.Length > 0)
            .ToHashSet();
        Query.Where(c => normalized.Contains(c.Code.ToUpper()));
    }
}
