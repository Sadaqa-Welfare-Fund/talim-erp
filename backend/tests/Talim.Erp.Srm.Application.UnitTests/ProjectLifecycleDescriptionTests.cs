using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the approval and rejection handlers write into a description — which, until this was added, nothing
/// checked. Both used to compose their actor's bare id into the text
/// (<c>"Project approved by c0f82899-…"</c>), and both stopped: the actor is carried by the row's
/// <c>actor</c> field, resolved on read, and by <c>Project.ApprovedByUserId</c> on the aggregate.
/// <para>
/// The events still carry their actor ids, so each test passes one and asserts it does not reach the text. An
/// event with a null actor would pass these assertions without proving anything.
/// </para>
/// </summary>
public class ProjectLifecycleDescriptionTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _projectId = Guid.NewGuid();
    private readonly Guid _actor = Guid.NewGuid();
    private readonly Mock<IProjectActivityLogRepository> _repository = new();
    private ProjectActivityLog? _written;

    public ProjectLifecycleDescriptionTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<ProjectActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<ProjectActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((ProjectActivityLog log, CancellationToken _) => log);
    }

    [Fact]
    public async Task A_manager_assignment_describes_the_move_and_names_no_manager()
    {
        var manager = Guid.NewGuid();

        await new ProjectManagerAssignedDomainEventHandler(_repository.Object)
            .Handle(
                new ProjectManagerAssignedDomainEvent(_projectId, Occurred, previousManagerUserId: null, manager, "Winter Shelter"),
                CancellationToken.None);

        Assert.NotNull(_written);
        Assert.Equal("ManagerAssigned", _written.Action);
        Assert.Equal("Manager assigned.", _written.Description);
        Assert.DoesNotContain(manager.ToString(), _written.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_approval_describes_the_move_and_names_no_actor()
    {
        await new ProjectApprovedDomainEventHandler(_repository.Object)
            .Handle(new ProjectApprovedDomainEvent(_projectId, Occurred, _actor), CancellationToken.None);

        Assert.NotNull(_written);
        Assert.Equal("Planned", _written.Action);
        Assert.Equal("Project approved.", _written.Description);
        Assert.DoesNotContain(_actor.ToString(), _written.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_rejection_keeps_its_reason_and_names_no_actor()
    {
        await new ProjectRejectedDomainEventHandler(_repository.Object)
            .Handle(
                new ProjectRejectedDomainEvent(_projectId, Occurred, _actor, "budget not justified"),
                CancellationToken.None);

        Assert.NotNull(_written);
        Assert.Equal("Rejected", _written.Action);
        Assert.Equal("Project rejected: budget not justified", _written.Description);
        Assert.DoesNotContain(_actor.ToString(), _written.Description, StringComparison.Ordinal);
    }

    /// <summary>The reason is the half of the description that stayed. A rejection that lost it would be a row
    /// saying only that something was refused.</summary>
    [Fact]
    public async Task A_rejections_reason_survives_truncation_of_an_overlong_one()
    {
        await new ProjectRejectedDomainEventHandler(_repository.Object)
            .Handle(
                new ProjectRejectedDomainEvent(_projectId, Occurred, _actor, new string('x', 2000)),
                CancellationToken.None);

        Assert.NotNull(_written);
        Assert.Equal(ProjectActivityLog.MaxDescriptionLength, _written.Description.Length);
        Assert.StartsWith("Project rejected: ", _written.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(_actor.ToString(), _written.Description, StringComparison.Ordinal);
    }
}
