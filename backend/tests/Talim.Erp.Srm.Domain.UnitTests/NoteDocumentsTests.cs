using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// A note carries up to <see cref="Note.MaxDocuments"/> documents, written with it and never revised. These pin
/// the order (the order the caller sent), the normalisation (duplicates and empty ids collapse, first position
/// wins) and the cap.
/// </summary>
public class NoteDocumentsTests
{
    private static Note NewNote(IEnumerable<Guid>? documentIds = null) =>
        Note.Create("Photo of the pump house attached.", Guid.NewGuid(), partnerId: Guid.NewGuid(), documentIds: documentIds);

    [Fact]
    public void Create_without_documents_has_none()
    {
        var note = NewNote();

        Assert.Empty(note.Documents);
        Assert.Empty(note.DocumentIds);
    }

    [Fact]
    public void Create_keeps_documents_in_the_order_sent()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        var note = NewNote([c, a, b]);

        Assert.Equal([c, a, b], note.DocumentIds);
        Assert.Equal([0, 1, 2], note.Documents.Select(d => d.Position));
    }

    [Fact]
    public void Create_collapses_duplicates_keeping_first_position()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();

        var note = NewNote([a, b, a, Guid.Empty, c]);

        Assert.Equal([a, b, c], note.DocumentIds);
        Assert.Equal([0, 1, 2], note.Documents.Select(d => d.Position));
    }

    [Fact]
    public void Create_with_more_than_ten_documents_throws()
    {
        var ids = Enumerable.Range(0, Note.MaxDocuments + 1).Select(_ => Guid.NewGuid()).ToList();

        Assert.Throws<ArgumentOutOfRangeException>(() => NewNote(ids));
    }

    [Fact]
    public void Create_with_exactly_ten_documents_is_allowed()
    {
        var ids = Enumerable.Range(0, Note.MaxDocuments).Select(_ => Guid.NewGuid()).ToList();

        var note = NewNote(ids);

        Assert.Equal(ids, note.DocumentIds);
    }

    /// <summary>Append-only, exactly as for tags: no mutator touches the documents after creation.</summary>
    [Fact]
    public void A_note_offers_no_way_to_change_its_documents_after_creation()
    {
        var mutators = typeof(Note).GetMethods()
            .Where(m => m.DeclaringType == typeof(Note) && !m.IsStatic && !m.IsSpecialName && m.Name.Contains("Document"));

        Assert.Empty(mutators);
    }
}
