namespace Talim.Erp.Srm.Domain.Notes.Aggregates;

/// <summary>
/// A note ↔ document reference — a link child entity of the Note aggregate carrying the document's id and the
/// position it was attached at (reference-by-id; Note never navigates into the Document aggregate). Persisted in
/// its own join table with an FK to the Documents table.
/// <para>
/// Not a <see cref="Common.Tags.TagLink"/>: order matters here and not there, and the two sets are governed by
/// different rules (a document may live on any record; a tag is a catalogue entry).
/// </para>
/// </summary>
public sealed class NoteDocument
{
    private NoteDocument()
    {
    }

    public NoteDocument(Guid documentId, int position)
    {
        DocumentId = documentId;
        Position = position;
    }

    public Guid DocumentId { get; private set; }

    /// <summary>Zero-based place in the order the caller sent the ids; reads list attachments by it.</summary>
    public int Position { get; private set; }
}
