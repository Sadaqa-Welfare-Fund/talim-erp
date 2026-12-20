using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

/// <summary>Finds a program area by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class ProgramAreaByNameSpecification : Specification<ProgramArea>
{
    public ProgramAreaByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(p => p.Name.ToLower() == normalized);
    }
}
