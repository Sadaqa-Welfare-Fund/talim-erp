using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Campaigns.Aggregates;

/// <summary>
/// A campaign ↔ tag reference — a link child entity of the Campaign aggregate carrying only the tag's id
/// (reference-by-id; Campaign never navigates into the Tag aggregate). Persisted in its own join table with an
/// FK to the Tags table. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class CampaignTag : TagLink
{
    private CampaignTag()
    {
    }

    public CampaignTag(Guid tagId)
        : base(tagId)
    {
    }
}
