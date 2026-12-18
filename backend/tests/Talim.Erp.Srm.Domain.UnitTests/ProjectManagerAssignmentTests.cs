using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The project side of the manager-assignment gate: creation with a real manager announces it, an edit that
/// genuinely moves the manager announces it, and everything else — no manager at birth, same manager, empty
/// Guid, clearing, a guard-refused edit — is silent.
/// </summary>
public class ProjectManagerAssignmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly ProjectPeriod Period =
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static ProjectAggregate Create(Guid? managerUserId = null) => ProjectAggregate.Create(
        "  Winter Shelter  ", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Period, ProjectPriority.High, Guid.NewGuid(), 1.5m, managerUserId: managerUserId);

    private void SetDetails(ProjectAggregate p, Guid? manager) =>
        p.SetDetails("Winter Shelter", ProjectPriority.High, Guid.NewGuid(), null, null, manager, null, null, Now);

    [Fact]
    public void Create_WithAManager_RaisesWithTheTrimmedTitle()
    {
        var manager = Guid.NewGuid();

        var project = Create(manager);

        var assigned = Assert.Single(project.DomainEvents.OfType<ProjectManagerAssignedDomainEvent>());
        Assert.Equal(project.Id, assigned.ProjectId);
        Assert.Equal(Now, assigned.OccurredOnUtc);
        Assert.Null(assigned.PreviousManagerUserId);
        Assert.Equal(manager, assigned.NewManagerUserId);
        Assert.Equal("Winter Shelter", assigned.Title);
    }

    [Fact]
    public void Create_WithoutAManager_RaisesNothing()
    {
        Assert.Empty(Create().DomainEvents.OfType<ProjectManagerAssignedDomainEvent>());
    }

    [Fact]
    public void Create_WithAnEmptyGuidManager_RaisesNothing()
    {
        Assert.Empty(Create(Guid.Empty).DomainEvents.OfType<ProjectManagerAssignedDomainEvent>());
    }

    [Fact]
    public void SetDetails_ChangingTheManager_CarriesPreviousAndNew()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var project = Create(first);

        SetDetails(project, second);

        var events = project.DomainEvents.OfType<ProjectManagerAssignedDomainEvent>().ToList();
        Assert.Equal(2, events.Count);
        Assert.Equal(first, events[1].PreviousManagerUserId);
        Assert.Equal(second, events[1].NewManagerUserId);
    }

    [Fact]
    public void SetDetails_KeepingTheManager_RaisesNothingMore()
    {
        var manager = Guid.NewGuid();
        var project = Create(manager);

        SetDetails(project, manager);

        Assert.Single(project.DomainEvents.OfType<ProjectManagerAssignedDomainEvent>());
    }

    [Fact]
    public void SetDetails_ClearingOrEmptyGuid_IsSilent()
    {
        var manager = Guid.NewGuid();
        var project = Create(manager);

        SetDetails(project, null);
        SetDetails(project, Guid.Empty);

        Assert.Single(project.DomainEvents.OfType<ProjectManagerAssignedDomainEvent>());
        Assert.Equal(Guid.Empty, project.ManagerUserId);
    }

    /// <summary>Guards precede mutation, so a refused edit leaves no event behind.</summary>
    [Fact]
    public void SetDetails_Refused_RaisesNothing()
    {
        var project = Create();

        Assert.ThrowsAny<ArgumentException>(() =>
            project.SetDetails("  ", ProjectPriority.High, Guid.NewGuid(), null, null, Guid.NewGuid(), null, null, Now));

        Assert.Empty(project.DomainEvents.OfType<ProjectManagerAssignedDomainEvent>());
    }
}
