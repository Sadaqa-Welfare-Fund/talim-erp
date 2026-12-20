using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

/// <summary>Finds a language by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class LanguageByNameSpecification : Specification<Language>
{
    public LanguageByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(l => l.Name.ToLower() == normalized);
    }
}
