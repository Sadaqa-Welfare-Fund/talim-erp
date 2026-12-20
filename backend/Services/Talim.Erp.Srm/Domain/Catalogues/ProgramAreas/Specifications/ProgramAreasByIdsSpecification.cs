using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

/// <summary>Loads the program areas whose ids are in the given set — one lookup so a partner write can
/// verify every referenced program-area id exists.</summary>
public sealed class ProgramAreasByIdsSpecification : Specification<ProgramArea>
{
    public ProgramAreasByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(p => set.Contains(p.Id));
    }
}
