using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;

namespace Talim.Erp.Srm.Domain.Campaigns.Specifications;

/// <summary>
/// Matches the campaigns whose ids are in the given set — one lookup so a read referencing a campaign can name
/// it without a query per row.
/// <para>
/// Criteria-only: the tag links are not included — an { id, name } projection would discard them anyway.
/// </para>
/// </summary>
public sealed class CampaignsByIdsSpecification : Specification<Campaign>
{
    public CampaignsByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(c => set.Contains(c.Id));
    }
}
