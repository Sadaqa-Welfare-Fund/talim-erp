using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Contacts.Aggregates;

/// <summary>
/// A contact ↔ tag reference — a link child entity of the Contact aggregate carrying only the tag's id
/// (reference-by-id; Contact never navigates into the Tag aggregate). Persisted in its own join table with an
/// FK to the Tags table. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class ContactTag : TagLink
{
    private ContactTag()
    {
    }

    public ContactTag(Guid tagId)
        : base(tagId)
    {
    }
}
