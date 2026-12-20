using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Campaigns.Events;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

// Every Campaign domain-event handler appends exactly one activity-log row carrying the right action and the
// event's timestamp. The repository is mocked; AddAsync is captured and echoed back.
public class CampaignActivityLogHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _campaignId = Guid.NewGuid();
    private readonly Mock<ICampaignActivityLogRepository> _repository = new();
    private CampaignActivityLog? _written;

    public CampaignActivityLogHandlerTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<CampaignActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<CampaignActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((CampaignActivityLog log, CancellationToken _) => log);
    }

    private void AssertWritten(string action)
    {
        _repository.Verify(
            r => r.AddAsync(It.IsAny<CampaignActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(_written);
        Assert.Equal(_campaignId, _written!.CampaignId);
        Assert.Equal(action, _written.Action);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
    }

    [Fact]
    public async Task Created_WritesCreatedRow()
    {
        await new CampaignCreatedDomainEventHandler(_repository.Object)
            .Handle(new CampaignCreatedDomainEvent(_campaignId, "Winter Appeal", Occurred), CancellationToken.None);
        AssertWritten("Created");
    }

    [Fact]
    public async Task ManagerAssigned_WritesTheRow_WithNoIdInTheText()
    {
        var manager = Guid.NewGuid();

        await new CampaignManagerAssignedDomainEventHandler(_repository.Object)
            .Handle(
                new CampaignManagerAssignedDomainEvent(_campaignId, Occurred, previousManagerUserId: null, manager, "Winter Appeal"),
                CancellationToken.None);

        AssertWritten("ManagerAssigned");
        Assert.Equal("Manager assigned.", _written!.Description);
        Assert.DoesNotContain(manager.ToString(), _written.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Planned_WritesPlannedRow()
    {
        await new CampaignPlannedDomainEventHandler(_repository.Object)
            .Handle(new CampaignPlannedDomainEvent(_campaignId, Occurred), CancellationToken.None);
        AssertWritten("Planned");
    }

    [Fact]
    public async Task Activated_WritesActivatedRow()
    {
        await new CampaignActivatedDomainEventHandler(_repository.Object)
            .Handle(new CampaignActivatedDomainEvent(_campaignId, Occurred), CancellationToken.None);
        AssertWritten("Activated");
    }

    [Fact]
    public async Task Completed_WritesCompletedRow()
    {
        await new CampaignCompletedDomainEventHandler(_repository.Object)
            .Handle(new CampaignCompletedDomainEvent(_campaignId, Occurred), CancellationToken.None);
        AssertWritten("Completed");
    }

    [Fact]
    public async Task Reopened_WritesReopenedRow()
    {
        await new CampaignReopenedDomainEventHandler(_repository.Object)
            .Handle(new CampaignReopenedDomainEvent(_campaignId, Occurred), CancellationToken.None);
        AssertWritten("Reopened");
    }

    [Fact]
    public async Task Archived_WritesArchivedRow()
    {
        await new CampaignArchivedDomainEventHandler(_repository.Object)
            .Handle(new CampaignArchivedDomainEvent(_campaignId, Occurred), CancellationToken.None);
        AssertWritten("Archived");
    }

    [Fact]
    public async Task Restored_WritesRestoredRow()
    {
        await new CampaignRestoredDomainEventHandler(_repository.Object)
            .Handle(new CampaignRestoredDomainEvent(_campaignId, Occurred), CancellationToken.None);
        AssertWritten("Restored");
    }
}
