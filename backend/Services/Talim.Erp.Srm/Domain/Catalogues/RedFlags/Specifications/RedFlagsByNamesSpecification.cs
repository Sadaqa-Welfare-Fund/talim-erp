using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

/// <summary>Finds the red flags whose (case-insensitive) names are in the given set — one lookup so a
/// bulk create can partition its payload into new vs already-existing.</summary>
public sealed class RedFlagsByNamesSpecification : Specification<RedFlag>
{
    public RedFlagsByNamesSpecification(IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(f => normalized.Contains(f.Name.ToLower()));
    }
}
