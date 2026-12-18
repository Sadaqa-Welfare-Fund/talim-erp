using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

/// <summary>Ordered list of campaign types, optionally filtered to active only. Read-only projection.</summary>
public sealed class CampaignTypesListSpecification : Specification<CampaignType>
{
    public CampaignTypesListSpecification(bool? activeOnly)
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
