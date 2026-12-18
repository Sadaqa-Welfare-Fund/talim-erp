using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Domain.Projects.Specifications;

/// <summary>
/// The activity rows behind a project's lifecycle stepper: its status transitions only, oldest first. Pause and
/// resume are left out — they are an axis of their own, already on the project — and so is every edit. A
/// lifecycle has at most seven such rows, so the read is unpaged; it rides the <c>(ProjectId, OccurredOnUtc)</c>
/// index.
/// </summary>
public sealed class ProjectLifecycleActivitySpecification : Specification<ProjectActivityLog>
{
    /// <summary>The log actions that are status transitions. <c>Created</c> stands for Draft; the rest are the
    /// <c>ProjectStatus</c> codes the transition handlers write.</summary>
    public static readonly IReadOnlyList<string> TransitionActions =
        ["Created", "Proposal", "Planned", "Rejected", "InProgress", "Completed", "Cancelled"];

    public ProjectLifecycleActivitySpecification(Guid projectId)
    {
        // A local set, as CampaignsByIdsSpecification does: EF parameterises a captured collection's
        // Contains; a static list or an array (span-bound Contains on C# 14) is not a shape it has proven here.
        var actions = TransitionActions.ToHashSet();
        Query
            .Where(log => log.ProjectId == projectId && actions.Contains(log.Action))
            // Id as a tiebreak: rows written in one transaction share OccurredOnUtc exactly.
            .OrderBy(log => log.OccurredOnUtc)
            .ThenBy(log => log.Id)
            .AsNoTracking();
    }
}
