using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

/// <summary>Finds the languages whose (case-insensitive) names are in the given set — one lookup so a
/// bulk create can partition its payload into new vs already-existing.</summary>
public sealed class LanguagesByNamesSpecification : Specification<Language>
{
    public LanguagesByNamesSpecification(IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(l => normalized.Contains(l.Name.ToLower()));
    }
}
