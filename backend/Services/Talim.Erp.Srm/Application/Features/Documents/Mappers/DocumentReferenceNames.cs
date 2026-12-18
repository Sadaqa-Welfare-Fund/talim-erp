using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Documents.Mappers;

/// <summary>
/// The names a document's references resolve to: looked up by the handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// <para>
/// Named <c>ReferenceNames</c> rather than <c>CatalogueNames</c> because only one of the three kinds it holds is
/// a catalogue: the document type. The uploader is a user in another module and the owner is an aggregate in
/// this one, and calling either a catalogue would carry over an inaccuracy — the same reason
/// <c>NoteReferenceNames</c> takes this name.
/// </para>
/// </summary>
/// <remarks>
/// Built from one lookup per reference, never one per row, and never filtered by <c>IsActive</c> or status — a
/// document filed under a since-retired type, or uploaded by somebody who has since left, still reads back with
/// that row's name.
/// </remarks>
public sealed class DocumentReferenceNames
{
    private readonly Dictionary<Guid, string> _names;
    private readonly Dictionary<Guid, IReadOnlyCollection<DocumentNoteDto>> _notes;

    private DocumentReferenceNames(
        Dictionary<Guid, string> names, Dictionary<Guid, IReadOnlyCollection<DocumentNoteDto>> notes)
    {
        _names = names;
        _notes = notes;
    }

    public static DocumentReferenceNames Empty { get; } = new([], []);

    /// <summary>Folds every reference set into one id → name map, so a caller never has to say which set it is
    /// asking about. The sets are disjoint by construction — one lookup per reference, each against its own
    /// table, each returning distinct rows — and <c>Add</c> holds them to it rather than letting a later pair
    /// overwrite an earlier one. A duplicate key here is a resolver handing the same set in twice, which the
    /// indexer would swallow and answer with a plausible wrong name; failing where the map is built points at
    /// the mistake instead of at the response that showed it.</summary>
    public static DocumentReferenceNames From(params IEnumerable<(Guid Id, string Name)>[] references)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in references.SelectMany(r => r))
        {
            names.Add(id, name);
        }

        return new DocumentReferenceNames(names, []);
    }

    /// <summary>The same names with the notes each document is on, keyed by DOCUMENT id in a map of their own — a
    /// note is a record, not a name. The pairs arrive in the order the notes should read (newest first); a note on
    /// two documents arrives once per document.</summary>
    public DocumentReferenceNames WithNotes(IEnumerable<(Guid DocumentId, DocumentNoteDto Note)> notes) =>
        new(_names, notes
            .GroupBy(pair => pair.DocumentId, pair => pair.Note)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<DocumentNoteDto>)g.ToList()));

    /// <summary>The visible notes a document is on, newest first; empty when none, or when notes were not
    /// resolved for this caller.</summary>
    public IReadOnlyCollection<DocumentNoteDto> NotesFor(Guid documentId) =>
        _notes.TryGetValue(documentId, out var list) ? list : [];

    /// <summary>The name for a reference, falling back to the id when the row is missing. For the type and the
    /// owner that should be impossible — both are foreign keys — so this reads as visibly wrong rather than a
    /// 500 if it ever happens. For the uploader it is the real fallback: that id carries no foreign key, so a
    /// user the mirror has not seen renders as their id rather than as nothing.</summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
