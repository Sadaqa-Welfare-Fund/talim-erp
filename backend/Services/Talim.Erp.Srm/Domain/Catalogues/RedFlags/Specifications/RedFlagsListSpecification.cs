using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

/// <summary>Ordered list of red flags, optionally filtered to active only. Read-only projection.</summary>
public sealed class RedFlagsListSpecification : Specification<RedFlag>
{
    public RedFlagsListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(f => f.IsActive);
        }

        Query
            .OrderBy(f => f.Name)
            .AsNoTracking();
    }
}
