using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Note carries tags through the shared tag core, but on its own terms: a note is append-only, so its tags are
/// part of what it is created with and nothing can change them afterwards. These pin that wiring — the
/// normalization rules themselves are <c>TagLinksTests</c>'.
/// </summary>
public class NoteTagsTests
{
    private static Note NewNote(IEnumerable<Guid>? tagIds = null) =>
        Note.Create("The kickoff went well.", Guid.NewGuid(), partnerId: Guid.NewGuid(), tagIds: tagIds);

    [Fact]
    public void A_note_written_without_tags_has_none()
    {
        var note = NewNote();

        Assert.Empty(note.Tags);
        Assert.Empty(note.TagIds);
    }

    [Fact]
    public void A_note_is_created_with_its_tags()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var note = NewNote([a, b]);

        Assert.Equal([a, b], note.TagIds);
    }

    [Fact]
    public void Created_tags_are_de_duplicated_and_empty_ids_dropped()
    {
        var tagId = Guid.NewGuid();

        var note = NewNote([tagId, tagId, Guid.Empty]);

        Assert.Equal([tagId], note.TagIds);
    }

    /// <summary>Append-only: correcting a note's tags means retracting it and writing another, exactly as for
    /// its body. A public mutator would be the first thing on the aggregate that could change after creation.</summary>
    [Fact]
    public void A_note_offers_no_way_to_change_its_tags_after_creation()
    {
        var mutators = typeof(Note).GetMethods()
            .Where(m => m.DeclaringType == typeof(Note) && !m.IsStatic && !m.IsSpecialName && m.Name.Contains("Tag"));

        Assert.Empty(mutators);
    }
}
