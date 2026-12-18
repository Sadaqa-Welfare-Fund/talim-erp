using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Partners.Aggregates;

/// <summary>
/// A partner ↔ tag reference — a link child entity of the Partner aggregate carrying only the tag's id
/// (reference-by-id; Partner never navigates into the Tag aggregate). Persisted in its own join table with an
/// FK to the Tags table. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class PartnerTag : TagLink
{
    private PartnerTag()
    {
    }

    public PartnerTag(Guid tagId)
        : base(tagId)
    {
    }
}
