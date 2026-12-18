using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;

/// <summary>Finds a partner type by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class PartnerTypeByNameSpecification : Specification<PartnerType>
{
    public PartnerTypeByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(t => t.Name.ToLower() == normalized);
    }
}
