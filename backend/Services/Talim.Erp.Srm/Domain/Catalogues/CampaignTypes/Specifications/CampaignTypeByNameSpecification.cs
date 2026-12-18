using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

/// <summary>Finds a campaign type by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class CampaignTypeByNameSpecification : Specification<CampaignType>
{
    public CampaignTypeByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(t => t.Name.ToLower() == normalized);
    }
}
