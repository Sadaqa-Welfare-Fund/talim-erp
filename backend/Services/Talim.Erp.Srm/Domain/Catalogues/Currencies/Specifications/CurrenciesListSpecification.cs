using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Currencies.Specifications;

/// <summary>Ordered list of currencies (by code), optionally filtered to active only. Read-only projection.</summary>
public sealed class CurrenciesListSpecification : Specification<Currency>
{
    public CurrenciesListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(c => c.IsActive);
        }
        Query.OrderBy(c => c.Code).AsNoTracking();
    }
}
