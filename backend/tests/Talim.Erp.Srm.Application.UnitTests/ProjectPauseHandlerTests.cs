using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

// The health-axis handlers append exactly one activity-log row; Paused carries its reason in the description.
public class ProjectPauseHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _projectId = Guid.NewGuid();
    private readonly Mock<IProjectActivityLogRepository> _repository = new();
    private ProjectActivityLog? _written;

    public ProjectPauseHandlerTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<ProjectActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<ProjectActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((ProjectActivityLog log, CancellationToken _) => log);
    }

    [Fact]
    public async Task Paused_WritesPausedRow_WithReason()
    {
        await new ProjectPausedDomainEventHandler(_repository.Object)
            .Handle(new ProjectPausedDomainEvent(_projectId, Occurred, Guid.NewGuid(), "donor froze"), CancellationToken.None);

        _repository.Verify(r => r.AddAsync(It.IsAny<ProjectActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(_written);
        Assert.Equal("Paused", _written!.Action);
        Assert.Contains("donor froze", _written.Description);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
    }

    [Fact]
    public async Task Resumed_WritesResumedRow()
    {
        await new ProjectResumedDomainEventHandler(_repository.Object)
            .Handle(new ProjectResumedDomainEvent(_projectId, Occurred), CancellationToken.None);

        Assert.NotNull(_written);
        Assert.Equal("Resumed", _written!.Action);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
    }
}
