using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Tasks.Mappers;

/// <summary>
/// Resolves the names behind a task's references, so a response can carry `{ id, name }` without the aggregate
/// ever knowing what a Tag or a Campaign is.
/// <para>
/// Every handler returning a task needs this — the writes as much as the reads: a write handler's mutation may
/// touch no reference, but its response projects them all.
/// </para>
/// </summary>
public interface ITaskCatalogueNameResolver
{
    /// <summary>Every reference a full task response names: its type, its tags, its assignee and any transition
    /// actor, and whichever one of partner, campaign, project or contact it hangs off. They fold into the same
    /// id → name map — the ids come from different tables and cannot collide. The users are reached through a
    /// cross-module seam rather than a repository, this module having no table to read them from.</summary>
    Task<TaskCatalogueNames> ResolveAsync(TaskItem task, CancellationToken cancellationToken);

    /// <summary>
    /// The same references, for a whole page. Each costs one lookup for the page, never one per row: the ids
    /// collapse to the handful of distinct values in use.
    /// <para>
    /// Unlike a project — whose type, country, currency, campaign and partner are all required together — a
    /// task names exactly one of the four, so a single-row page gives exactly one of the owner lookups work to
    /// do and the other three none. A reference no row in the page carries is not queried at all.
    /// </para>
    /// </summary>
    Task<TaskCatalogueNames> ResolveForListAsync(IEnumerable<TaskItem> tasks, CancellationToken cancellationToken);
}
