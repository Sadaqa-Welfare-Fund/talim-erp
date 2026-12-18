using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

/// <summary>Loads the languages whose ids are in the given set — one lookup so a partner write can verify
/// every referenced language id exists.</summary>
public sealed class LanguagesByIdsSpecification : Specification<Language>
{
    public LanguagesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(l => set.Contains(l.Id));
    }
}
