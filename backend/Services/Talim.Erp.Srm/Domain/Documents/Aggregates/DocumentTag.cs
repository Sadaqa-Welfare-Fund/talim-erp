using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Documents.Aggregates;

/// <summary>
/// A document ↔ tag reference — a link child entity of the Document aggregate carrying only the tag's id
/// (reference-by-id; Document never navigates into the Tag aggregate). Persisted in its own join table with an FK
/// to the Tags table. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class DocumentTag : TagLink
{
    private DocumentTag()
    {
    }

    public DocumentTag(Guid tagId)
        : base(tagId)
    {
    }
}
