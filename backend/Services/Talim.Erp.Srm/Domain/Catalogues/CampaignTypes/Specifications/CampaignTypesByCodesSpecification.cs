using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

/// <summary>Finds the campaign types whose codes are in the given set — so a create/update can reject a code
/// that already belongs to a different type.</summary>
public sealed class CampaignTypesByCodesSpecification : Specification<CampaignType>
{
    public CampaignTypesByCodesSpecification(IEnumerable<string> codes)
    {
        var set = codes.Select(c => (c ?? string.Empty).Trim().ToUpper()).Where(c => c.Length > 0).ToHashSet();
        Query.Where(t => set.Contains(t.Code.ToUpper()));
    }
}
