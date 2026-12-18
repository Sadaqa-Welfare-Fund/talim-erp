using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Projects.Mappers;

/// <summary>
/// Resolves the names behind a project's references, so a response can carry `{ id, name }` without the
/// aggregate ever knowing what a Country or a Campaign is.
/// <para>
/// Every handler returning a project needs this — the writes as much as the reads: a write handler's mutation
/// may touch no reference, but its response projects them all.
/// </para>
/// </summary>
public interface IProjectCatalogueNameResolver
{
    /// <summary>Every reference a full project response names: its type, country and currency, the campaign it
    /// runs under, the partner delivering it, and the manager and pause actor. None of the last four is a
    /// catalogue, but they are resolved the same way and fold into the same id → name map — the ids come from
    /// different tables and cannot collide. The users come through a cross-module seam rather than a
    /// repository. Its tags too — the list row carries none, so only this path looks them up.</summary>
    Task<ProjectCatalogueNames> ResolveAsync(Project project, CancellationToken cancellationToken);

    /// <summary>
    /// The same references, for a whole page. Type, country, currency, campaign and partner are all **scalar
    /// columns** on `Projects`, so resolving them joins no link table and the list's SQL shape is unchanged.
    /// <para>
    /// Each reference costs one lookup for the whole page, never one per row: the ids collapse to the handful of
    /// distinct values in use. That is what makes naming the campaign and the partner affordable in a list at
    /// all.
    /// </para>
    /// </summary>
    Task<ProjectCatalogueNames> ResolveForListAsync(IEnumerable<Project> projects, CancellationToken cancellationToken);
}
