using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

/// <summary>Loads the campaign types whose ids are in the given set — so a campaign write can verify the
/// referenced campaign type id exists.</summary>
public sealed class CampaignTypesByIdsSpecification : Specification<CampaignType>
{
    public CampaignTypesByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
