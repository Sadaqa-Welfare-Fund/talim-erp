using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

/// <summary>Finds the program areas whose (case-insensitive) names are in the given set — one lookup so a
/// bulk create can partition its payload into new vs already-existing.</summary>
public sealed class ProgramAreasByNamesSpecification : Specification<ProgramArea>
{
    public ProgramAreasByNamesSpecification(IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(p => normalized.Contains(p.Name.ToLower()));
    }
}
