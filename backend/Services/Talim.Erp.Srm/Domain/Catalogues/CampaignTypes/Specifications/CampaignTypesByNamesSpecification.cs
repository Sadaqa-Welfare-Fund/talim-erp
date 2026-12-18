using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

/// <summary>Finds the campaign types whose (case-insensitive) names are in the given set — one lookup so a
/// bulk create can partition its payload into new vs already-existing.</summary>
public sealed class CampaignTypesByNamesSpecification : Specification<CampaignType>
{
    public CampaignTypesByNamesSpecification(IEnumerable<string> names)
    {
        var normalized = names
            .Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(n => n.Length > 0)
            .ToHashSet();

        Query.Where(t => normalized.Contains(t.Name.ToLower()));
    }
}
