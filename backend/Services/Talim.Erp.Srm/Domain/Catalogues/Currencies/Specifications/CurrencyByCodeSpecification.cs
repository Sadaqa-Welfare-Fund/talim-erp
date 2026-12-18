using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

/// <summary>Finds a currency by its ISO code (case-insensitive) for the unique-code check on update.</summary>
public sealed class CurrencyByCodeSpecification : Specification<Currency>
{
    public CurrencyByCodeSpecification(string code)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpper();
        Query.Where(c => c.Code.ToUpper() == normalized);
    }
}
