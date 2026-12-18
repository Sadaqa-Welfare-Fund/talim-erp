using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The rows behind a project's lifecycle stepper: its status transitions only, oldest first. Pause and resume
/// are a separate axis already on the project, and edits are not steps.
/// </summary>
public class ProjectLifecycleActivitySpecificationTests
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProjectId = Guid.NewGuid();

    private static ProjectActivityLog Log(string action, int hourOffset, Guid? projectId = null) =>
        ProjectActivityLog.Create(projectId ?? ProjectId, action, action, Base.AddHours(hourOffset));

    private static List<string> Evaluate(params ProjectActivityLog[] source) =>
        new ProjectLifecycleActivitySpecification(ProjectId).Evaluate(source).Select(l => l.Action).ToList();

    [Fact]
    public void KeepsTheStatusTransitionsOldestFirst()
    {
        var result = Evaluate(
            Log("InProgress", 3), Log("Created", 0), Log("Planned", 2), Log("Proposal", 1), Log("Completed", 4));

        Assert.Equal(["Created", "Proposal", "Planned", "InProgress", "Completed"], result);
    }

    [Fact]
    public void KeepsRejectedAndCancelled()
    {
        Assert.Equal(["Rejected", "Cancelled"], Evaluate(Log("Rejected", 0), Log("Cancelled", 1)));
    }

    [Fact]
    public void LeavesOutPauseResumeAndOtherActions()
    {
        var result = Evaluate(
            Log("Created", 0), Log("Paused", 1), Log("Resumed", 2), Log("Updated", 3), Log("ManagerAssigned", 4));

        Assert.Equal(["Created"], result);
    }

    [Fact]
    public void LeavesOutOtherProjects()
    {
        Assert.Empty(Evaluate(Log("Created", 0, Guid.NewGuid())));
    }
}
