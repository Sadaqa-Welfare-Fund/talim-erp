using Ardalis.Result;
using Ardalis.Specification;
using Moq;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectLifecycle;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Domain.Projects.Enums;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The project's lifecycle: one entry per status transition the log holds, with the reasons read from the
/// aggregate (the log description is cut at 500 characters, a reason may run to 1000).
/// </summary>
public class GetProjectLifecycleQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTime Start = new(2026, 3, 1);
    private static readonly DateTime End = new(2026, 12, 20);

    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IProjectActivityLogRepository> _logs = new();
    private readonly Mock<IActivityActorNameResolver> _actors = new();

    public GetProjectLifecycleQueryHandlerTests()
    {
        _actors
            .Setup(a => a.ResolveForListAsync(It.IsAny<IEnumerable<string?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ActivityActorNames.Empty);
        Logs();
    }

    private static ProjectAggregate NewProject() => ProjectAggregate.Create(
        "Wells", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        ProjectPeriod.Create(Start, End), ProjectPriority.Low, Guid.NewGuid(), 1.5m);

    private ProjectAggregate Seeded(ProjectAggregate project)
    {
        _projects.Setup(r => r.GetByIdAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);
        return project;
    }

    private void Logs(params ProjectActivityLog[] rows) =>
        _logs.Setup(r => r.ListAsync(It.IsAny<ISpecification<ProjectActivityLog>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows.ToList());

    private Task<Result<Talim.Erp.Srm.Application.DTOs.ProjectLifecycleDto>> Run(Guid id) =>
        new GetProjectLifecycleQueryHandler(_projects.Object, _logs.Object, _actors.Object)
            .Handle(new GetProjectLifecycleQuery(id), CancellationToken.None).AsTask();

    [Fact]
    public async Task AMissingProjectIsNotFound()
    {
        var result = await Run(Guid.NewGuid());

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task ListsOneEntryPerTransitionRow()
    {
        var project = Seeded(NewProject());
        Logs(
            ProjectActivityLog.Create(project.Id, "Created", "c", Now),
            ProjectActivityLog.Create(project.Id, "Proposal", "p", Now.AddDays(1)));

        var result = await Run(project.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Created", "Proposal"], result.Value.Entries.Select(e => e.Status));
        Assert.Equal(Now.AddDays(1), result.Value.Entries[1].OccurredOnUtc);
        Assert.Null(result.Value.Entries[1].Actor);
    }

    [Fact]
    public async Task ReadsTheRejectionReasonFromTheProject()
    {
        var project = NewProject();
        project.Submit(Now);
        var reason = new string('r', 900);
        project.Reject(Guid.NewGuid(), reason, Now);
        Seeded(project);

        var result = await Run(project.Id);

        Assert.Equal(reason, result.Value.RejectionReason);
        Assert.Null(result.Value.CancellationReason);
    }

    [Fact]
    public async Task ReadsTheCancellationReasonFromTheProject()
    {
        var project = NewProject();
        project.Cancel(Guid.NewGuid(), "Donor withdrew", Now);
        Seeded(project);
        Logs(ProjectActivityLog.Create(project.Id, "Cancelled", "x", Now));

        var result = await Run(project.Id);

        Assert.Equal("Donor withdrew", result.Value.CancellationReason);
        Assert.Single(result.Value.Entries);
    }

    [Fact]
    public async Task ACancelledProjectOlderThanTheLogStillGetsItsCancelledEntry()
    {
        var project = NewProject();
        var by = Guid.NewGuid();
        var on = Now.AddDays(5);
        project.Cancel(by, "Donor withdrew", on);
        Seeded(project);

        var result = await Run(project.Id);

        var entry = Assert.Single(result.Value.Entries);
        Assert.Equal("Cancelled", entry.Status);
        Assert.Equal(on, entry.OccurredOnUtc);
        Assert.Equal(by, entry.Actor?.Id);
    }
}
