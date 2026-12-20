using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Notes.Aggregates;

/// <summary>
/// A note ↔ tag reference — a link child entity of the Note aggregate carrying only the tag's id
/// (reference-by-id; Note never navigates into the Tag aggregate). Persisted in its own join table with an FK to
/// the Tags table. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class NoteTag : TagLink
{
    private NoteTag()
    {
    }

    public NoteTag(Guid tagId)
        : base(tagId)
    {
    }
}
