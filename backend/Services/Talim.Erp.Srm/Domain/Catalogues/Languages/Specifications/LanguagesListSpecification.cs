using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

/// <summary>Ordered list of languages, optionally filtered to active only. Read-only projection.</summary>
public sealed class LanguagesListSpecification : Specification<Language>
{
    public LanguagesListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(l => l.IsActive);
        }

        Query
            .OrderBy(l => l.Name)
            .AsNoTracking();
    }
}
