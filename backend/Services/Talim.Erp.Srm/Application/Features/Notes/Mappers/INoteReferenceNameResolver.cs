using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Notes.Mappers;

/// <summary>
/// Resolves the names behind a note's references, so a response can carry `{ id, name }` without the aggregate
/// ever knowing what a Partner or an Identity user is.
/// </summary>
public interface INoteReferenceNameResolver
{
    /// <summary>The author and whichever one of partner, campaign, project or contact the note hangs off. They
    /// fold into the same id → name map — the ids come from different tables and cannot collide. The author is
    /// reached through a cross-module seam rather than a repository, this module having no table to read users
    /// from.
    /// <para>
    /// <paramref name="followUpTask"/> is the task the caller has just created for this note, and it is passed
    /// rather than looked up because on the write path there is nothing to look up. The repository's
    /// <c>SaveChangesAsync</c> is a no-op and <c>TransactionBehavior</c> commits after the handler returns, so a
    /// task added moments ago is staged in the change tracker and invisible to a query. Reading it back would
    /// answer null and make the response deny a task it had just created. Null when the note carries no
    /// follow-up.
    /// </para>
    /// <para>
    /// This overload serves the write path alone, which is why it takes the task at all. The read path uses
    /// <see cref="ResolveForListAsync"/>, where the rows are committed and the query is the right answer.
    /// </para>
    /// </summary>
    Task<NoteReferenceNames> ResolveAsync(Note note, TaskItem? followUpTask, CancellationToken cancellationToken);

    /// <summary>
    /// The same references, for a whole page. Each costs one lookup for the page, never one per row: the ids
    /// collapse to the handful of distinct values in use.
    /// <para>
    /// A note names exactly one owner, so a single-row page gives exactly one of the five owner lookups work to
    /// do and the other four none. A reference no row in the page carries is not queried at all.
    /// </para>
    /// </summary>
    /// <para>
    /// <paramref name="includeDocuments"/> is the caller's document permission, computed by the endpoint. False
    /// means attachments are neither looked up nor returned. <see cref="ResolveAsync"/> always resolves them: a
    /// create that sent ids already passed the permission gate, and one that sent none has nothing to resolve.
    /// </para>
    Task<NoteReferenceNames> ResolveForListAsync(
        IEnumerable<Note> notes, bool includeDocuments, CancellationToken cancellationToken);
}
