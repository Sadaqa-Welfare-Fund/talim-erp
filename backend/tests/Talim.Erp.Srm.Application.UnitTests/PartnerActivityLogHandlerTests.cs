using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

// Every Partner domain-event handler appends exactly one activity-log row carrying the right action and the
// event's timestamp. The repository is mocked; AddAsync is captured and echoed back.
public class PartnerActivityLogHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _partnerId = Guid.NewGuid();
    private readonly Mock<IPartnerActivityLogRepository> _repository = new();
    private PartnerActivityLog? _written;

    public PartnerActivityLogHandlerTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<PartnerActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((PartnerActivityLog log, CancellationToken _) => log);
    }

    private void AssertWritten(string action)
    {
        _repository.Verify(
            r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(_written);
        Assert.Equal(_partnerId, _written!.PartnerId);
        Assert.Equal(action, _written.Action);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
    }

    [Fact]
    public async Task Created_WritesCreatedRow()
    {
        await new PartnerCreatedDomainEventHandler(_repository.Object)
            .Handle(new PartnerCreatedDomainEvent(_partnerId, "Acme", Occurred), CancellationToken.None);
        AssertWritten("Created");
    }

    [Fact]
    public async Task Activated_WritesActivatedRow()
    {
        await new PartnerActivatedDomainEventHandler(_repository.Object)
            .Handle(new PartnerActivatedDomainEvent(_partnerId, Occurred), CancellationToken.None);
        AssertWritten("Activated");
    }

    [Fact]
    public async Task Suspended_WritesSuspendedRow()
    {
        await new PartnerSuspendedDomainEventHandler(_repository.Object)
            .Handle(new PartnerSuspendedDomainEvent(_partnerId, Occurred), CancellationToken.None);
        AssertWritten("Suspended");
    }

    [Fact]
    public async Task Archived_WritesArchivedRow()
    {
        await new PartnerArchivedDomainEventHandler(_repository.Object)
            .Handle(new PartnerArchivedDomainEvent(_partnerId, Occurred), CancellationToken.None);
        AssertWritten("Archived");
    }

    [Fact]
    public async Task Restored_WritesRestoredRow()
    {
        await new PartnerRestoredDomainEventHandler(_repository.Object)
            .Handle(new PartnerRestoredDomainEvent(_partnerId, Occurred), CancellationToken.None);
        AssertWritten("Restored");
    }

    [Fact]
    public async Task MouSigned_WritesMouSignedRow()
    {
        await new PartnerMouSignedDomainEventHandler(_repository.Object)
            .Handle(new PartnerMouSignedDomainEvent(_partnerId, null, Occurred), CancellationToken.None);
        AssertWritten("MouSigned");
    }

    [Fact]
    public async Task Approved_WritesApprovedRow()
    {
        await new PartnerApprovedForNewProjectsDomainEventHandler(_repository.Object)
            .Handle(new PartnerApprovedForNewProjectsDomainEvent(_partnerId, null, Occurred), CancellationToken.None);
        AssertWritten("Approved");
    }

    [Fact]
    public async Task ApprovalRevoked_WritesApprovalRevokedRow()
    {
        await new PartnerApprovalRevokedDomainEventHandler(_repository.Object)
            .Handle(new PartnerApprovalRevokedDomainEvent(_partnerId, null, Occurred), CancellationToken.None);
        AssertWritten("ApprovalRevoked");
    }

    [Fact]
    public async Task DueDiligenceChanged_WritesRow_WithStatusInDescription()
    {
        await new PartnerDueDiligenceChangedDomainEventHandler(_repository.Object)
            .Handle(new PartnerDueDiligenceChangedDomainEvent(_partnerId, "Completed", Occurred), CancellationToken.None);
        AssertWritten("DueDiligenceChanged");
        Assert.Contains("Completed", _written!.Description);
    }
}
