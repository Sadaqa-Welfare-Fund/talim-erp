using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;

/// <summary>Ordered list of partner types, optionally filtered to active only. Read-only projection.</summary>
public sealed class PartnerTypesListSpecification : Specification<PartnerType>
{
    public PartnerTypesListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(t => t.IsActive);
        }

        Query
            .OrderBy(t => t.Name)
            .AsNoTracking();
    }
}
