using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

// A risk transition writes exactly one activity-log row naming both levels and the score that produced them.
// The reader of a partner's history cannot infer the move from the rating row beside it, which is why this
// handler exists at all.
public class PartnerRiskLevelActivityLogHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 8, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _partnerId = Guid.NewGuid();
    private readonly Mock<IPartnerActivityLogRepository> _repository = new();
    private PartnerActivityLog? _written;

    public PartnerRiskLevelActivityLogHandlerTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<PartnerActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((PartnerActivityLog log, CancellationToken _) => log);
    }

    private async Task HandleAsync(RiskLevel previous, RiskLevel current, decimal? score) =>
        await new PartnerRiskLevelChangedDomainEventHandler(_repository.Object)
            .Handle(
                new PartnerRiskLevelChangedDomainEvent(_partnerId, previous, current, score, Occurred),
                CancellationToken.None);

    [Fact]
    public async Task WritesOneRowNamingBothLevelsAndTheScore()
    {
        await HandleAsync(RiskLevel.Medium, RiskLevel.High, 2.80m);

        _repository.Verify(
            r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(_written);
        Assert.Equal(_partnerId, _written!.PartnerId);
        Assert.Equal("RiskLevelChanged", _written.Action);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
        Assert.Equal("Risk level moved from Medium to High (score 2.80).", _written.Description);
    }

    [Fact]
    public async Task AbsentScore_ReadsAsNotAssessedRatherThanAsANumber()
    {
        await HandleAsync(RiskLevel.Low, RiskLevel.Unassessed, null);

        Assert.NotNull(_written);
        Assert.Equal("Risk level moved from Low to Not assessed (no score).", _written!.Description);
    }
}
