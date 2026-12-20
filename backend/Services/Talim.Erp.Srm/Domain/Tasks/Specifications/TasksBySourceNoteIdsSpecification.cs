using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Domain.Tasks.Specifications;

/// <summary>
/// Matches the tasks created by a note write, given the notes that wrote them — the reverse of
/// <see cref="TasksByIdsSpecification"/>, which matches on the tasks' own ids.
/// <para>
/// Set-based because its caller reads a whole page of notes at once and must resolve every follow-up in one
/// query. Resolving them one note at a time would put a query per row behind a list, which is the cost
/// <c>NoteReferenceNameResolver</c> exists to avoid.
/// </para>
/// <para>
/// Criteria-only, and for <see cref="TasksByIdsSpecification"/>'s reason: the caller projects an
/// { id, title, status } reference and never writes back, so loading the tag link rows would be a join with no
/// reader.
/// </para>
/// </summary>
public sealed class TasksBySourceNoteIdsSpecification : Specification<TaskItem>
{
    public TasksBySourceNoteIdsSpecification(IEnumerable<Guid> noteIds)
    {
        var set = noteIds.Distinct().ToHashSet();

        // The null guard is not redundant, though against the database it looks it: `NULL IN (…)` is never
        // true, so SQL would drop those rows on its own. It is here for the other evaluation path — Ardalis
        // compiles these criteria and runs them in LINQ-to-Objects for `Specification.Evaluate`, where `.Value`
        // on a null throws instead of answering false. A task written by `POST /api/tasks` carries no source
        // note, so that row is the ordinary case rather than a hypothetical one. Same shape as every sibling
        // that filters a nullable owner FK.
        Query.Where(t => t.SourceNoteId != null && set.Contains(t.SourceNoteId.Value));
    }
}
