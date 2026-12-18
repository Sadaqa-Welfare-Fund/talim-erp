using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

/// <summary>Finds a red flag by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class RedFlagByNameSpecification : Specification<RedFlag>
{
    public RedFlagByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(f => f.Name.ToLower() == normalized);
    }
}
