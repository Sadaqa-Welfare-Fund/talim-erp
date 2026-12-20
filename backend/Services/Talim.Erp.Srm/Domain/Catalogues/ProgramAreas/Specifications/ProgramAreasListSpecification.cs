using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

/// <summary>Ordered list of program areas, optionally filtered to active only. Read-only projection.</summary>
public sealed class ProgramAreasListSpecification : Specification<ProgramArea>
{
    public ProgramAreasListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(p => p.IsActive);
        }

        Query
            .OrderBy(p => p.Name)
            .AsNoTracking();
    }
}
