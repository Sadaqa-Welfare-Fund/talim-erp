using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;

namespace Talim.Erp.Srm.Domain.Campaigns.Specifications;

/// <summary>
/// Loads one campaign whole: the root plus its tag link rows.
/// <para>
/// The <c>Include</c> is what keeps a full-replace write honest. The inherited <c>GetByIdAsync</c> resolves to
/// <c>FindAsync</c>, which never loads a navigation: the tag write diffs against what is held, so a campaign
/// loaded without its tags would re-insert every kept tag (a duplicate key) and would fail rule A on a retired
/// tag it already carries. Reads need it too, or the response would name no tags.
/// </para>
/// <para>
/// The <c>Include</c> here is Ardalis.Specification's, not EF's, so the Domain layer names no persistence type.
/// </para>
/// </summary>
public sealed class CampaignByIdSpecification : Specification<Campaign>, ISingleResultSpecification<Campaign>
{
    public CampaignByIdSpecification(Guid id) =>
        Query.Where(c => c.Id == id)
            .Include(c => c.Tags);
}
