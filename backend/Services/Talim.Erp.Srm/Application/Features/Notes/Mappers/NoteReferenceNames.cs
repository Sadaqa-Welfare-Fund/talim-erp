using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Notes.Mappers;

/// <summary>
/// The names a note's references resolve to: looked up by the handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// <para>
/// Named <c>ReferenceNames</c> rather than <c>CatalogueNames</c>, unlike its four siblings: a note references
/// no catalogue at all. Its author is a user in another module and its owner is an aggregate in this one, and
/// calling either a catalogue would carry over an inaccuracy the other bags only tolerate because they do also
/// hold catalogues.
/// </para>
/// </summary>
/// <remarks>
/// Built from one lookup per reference, never one per row, and never filtered by <c>IsActive</c> or status — a
/// note naming a deactivated user or a cancelled project still reads back with that row's name.
/// </remarks>
public sealed class NoteReferenceNames
{
    private readonly Dictionary<Guid, string> _names;
    private readonly Dictionary<Guid, NoteFollowUpDto> _followUps;
    private readonly Dictionary<Guid, IReadOnlyCollection<NoteAttachmentDto>> _attachments;

    private NoteReferenceNames(
        Dictionary<Guid, string> names,
        Dictionary<Guid, NoteFollowUpDto> followUps,
        Dictionary<Guid, IReadOnlyCollection<NoteAttachmentDto>> attachments)
    {
        _names = names;
        _followUps = followUps;
        _attachments = attachments;
    }

    public static NoteReferenceNames Empty { get; } = new([], [], []);

    /// <summary>
    /// Folds every reference set into one id → name map, and carries the follow-ups the page's notes caused
    /// alongside it.
    /// <para>
    /// A caller never has to say which set it is asking about. The sets are disjoint by construction — one
    /// lookup per reference, each against its own table, each returning distinct rows — and <c>Add</c> holds
    /// them to it rather than letting a later pair overwrite an earlier one. A duplicate key here is a resolver
    /// handing the same set in twice, which the indexer would swallow and answer with a plausible wrong name;
    /// failing where the map is built points at the mistake instead of at the response that showed it.
    /// </para>
    /// <para>
    /// The follow-ups are keyed by NOTE id rather than by task id, and live in a separate map rather than in
    /// more entries of <c>_names</c> — not for tidiness: a follow-up carries a title AND a status, so it cannot
    /// ride an id → name dictionary. Keying it by the note also means the mapper asks the question it actually
    /// has — "does this note have one?" — instead of holding a task id it would have had to get from somewhere
    /// else first.
    /// </para>
    /// <para>
    /// <c>TryAdd</c> for those, deliberately unlike the <c>Add</c> above: one note has at most one follow-up
    /// today, but that is a property of the write path rather than of the schema, and a second row arriving
    /// here should not throw in the middle of a read. The first wins, which is stable for an ordered query.
    /// </para>
    /// </summary>
    /// <para>
    /// The attachments are keyed by NOTE id in a map of their own, like the follow-ups: an attachment is a
    /// record, not a name, and its document type's id must never meet the id → name map, where it could equal an
    /// id already there.
    /// </para>
    public static NoteReferenceNames From(
        IEnumerable<(Guid NoteId, NoteFollowUpDto FollowUp)> followUps,
        IEnumerable<(Guid NoteId, IReadOnlyCollection<NoteAttachmentDto> Attachments)> attachments,
        params IEnumerable<(Guid Id, string Name)>[] references)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in references.SelectMany(r => r))
        {
            names.Add(id, name);
        }

        var byNote = new Dictionary<Guid, NoteFollowUpDto>();
        foreach (var (noteId, followUp) in followUps)
        {
            byNote.TryAdd(noteId, followUp);
        }

        var attachmentsByNote = new Dictionary<Guid, IReadOnlyCollection<NoteAttachmentDto>>();
        foreach (var (noteId, list) in attachments)
        {
            attachmentsByNote.TryAdd(noteId, list);
        }

        return new NoteReferenceNames(names, byNote, attachmentsByNote);
    }

    /// <summary>The task a note caused, or null when none exists — including when the note recorded that one
    /// was required. That pairing is meaningful and the mapper passes it through untouched.</summary>
    public NoteFollowUpDto? FollowUpFor(Guid noteId) =>
        _followUps.TryGetValue(noteId, out var followUp) ? followUp : null;

    /// <summary>The documents a note carries, in the order they were attached — empty when none were resolved
    /// (no document permission, none attached, or all since removed).</summary>
    public IReadOnlyCollection<NoteAttachmentDto> AttachmentsFor(Guid noteId) =>
        _attachments.TryGetValue(noteId, out var list) ? list : [];

    /// <summary>The name for a reference, falling back to the id when the row is missing. For an owner that
    /// should be impossible — every one is an FK — so this reads as visibly wrong rather than a 500 if it ever
    /// happens. For the author it is the real fallback: that id carries no foreign key, so a user the mirror
    /// has not seen renders as their id rather than as nothing.</summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
