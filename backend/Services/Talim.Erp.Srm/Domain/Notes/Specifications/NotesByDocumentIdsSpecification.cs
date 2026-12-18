using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Domain.Notes.Specifications;

/// <summary>
/// The visible notes attached to any of the given documents, newest first — what the document read lists under
/// "On notes". Retracted notes drop out through the global soft-delete filter; their links survive but are never
/// read here. Tags and links load with the note (split, two collections), read-only.
/// </summary>
public sealed class NotesByDocumentIdsSpecification : Specification<Note>
{
    public NotesByDocumentIdsSpecification(IReadOnlyCollection<Guid> documentIds)
    {
        var ids = documentIds.Distinct().ToList();
        Query
            .Where(n => n.Documents.Any(d => ids.Contains(d.DocumentId)))
            .Include(n => n.Tags)
            .Include(n => n.Documents)
            .AsSplitQuery()
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedOnUtc)
            .ThenByDescending(n => n.Id);
    }
}
