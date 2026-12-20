using Microsoft.Extensions.Logging.Abstractions;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The projection that keeps <c>Partner.AssessmentScore</c> in step with the ratings. Both rating writes reach
/// it, through the same projector — the retraction path being the one that fails silently if it is ever
/// dropped, since the column would then be right after every recording and wrong after every correction.
/// </summary>
public class PartnerAssessmentScoreProjectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IPartnerAssessmentRatingRepository> _ratings = new();
    private readonly Partner _partner = PartnerTestData.ValidPartner();

    public PartnerAssessmentScoreProjectorTests() =>
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(_partner);

    private PartnerAssessmentScoreProjector Projector() =>
        new(_partners.Object, _ratings.Object, NullLogger<PartnerAssessmentScoreProjector>.Instance);

    private void SetupAggregates(params decimal[] criterionAverages) =>
        _ratings.Setup(r => r.GetCriterionAveragesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(criterionAverages.Select(a => new CriterionRatingAggregate(Guid.NewGuid(), a, 1)).ToList());

    [Fact]
    public async Task Refresh_StoresTheMacroAverage()
    {
        SetupAggregates(5m, 1m);

        await Projector().RefreshAsync(_partner.Id, Now, CancellationToken.None);

        Assert.Equal(3.00m, _partner.AssessmentScore);
        _partners.Verify(r => r.UpdateAsync(_partner, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Retracting the last live rating must return the column to absent — not to zero, which is a
    /// score somebody gave and is not even in the 1–5 range.</summary>
    [Fact]
    public async Task Refresh_WithNoRatingsLeft_StoresNullNotZero()
    {
        _partner.SetAssessmentScore(4.20m, Now);
        SetupAggregates();

        await Projector().RefreshAsync(_partner.Id, Now, CancellationToken.None);

        Assert.Null(_partner.AssessmentScore);
    }

    [Fact]
    public async Task Refresh_MissingPartner_SkipsWithoutThrowing()
    {
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Partner?)null);

        await Projector().RefreshAsync(Guid.NewGuid(), Now, CancellationToken.None);

        _partners.Verify(
            r => r.UpdateAsync(It.IsAny<Partner>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Both events reach the same projector. If one of these ever stops doing so, one of the two write
    /// paths leaves the column stale — and the retraction one leaves it stale after every correction.</summary>
    [Fact]
    public async Task BothEventHandlers_RefreshTheSamePartner()
    {
        var projector = new Mock<IPartnerAssessmentScoreProjector>();
        var partnerId = Guid.NewGuid();

        await new PartnerAssessmentRatingRecordedDomainEventHandler(projector.Object)
            .Handle(
                new PartnerAssessmentRatingRecordedDomainEvent(
                    partnerId, Guid.NewGuid(), "Financial Controls", 5, Now),
                CancellationToken.None);

        await new PartnerAssessmentRatingRetractedDomainEventHandler(projector.Object)
            .Handle(
                new PartnerAssessmentRatingRetractedDomainEvent(
                    partnerId, Guid.NewGuid(), "Financial Controls", 5, Now),
                CancellationToken.None);

        projector.Verify(p => p.RefreshAsync(partnerId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    /// <summary>Recording raises its event from the factory; retraction has to be asked, because the
    /// interceptor rewrites the delete without running domain code. Both must actually produce one.</summary>
    [Fact]
    public void BothWritePathsProduceAnEvent()
    {
        var rating = Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates.PartnerAssessmentRating.Create(
            _partner.Id, Guid.NewGuid(), "Financial Controls", 5, null, Guid.NewGuid(), Now);

        Assert.Contains(rating.DomainEvents, e => e is PartnerAssessmentRatingRecordedDomainEvent);

        rating.Retract(Now, "Financial Controls");

        Assert.Contains(rating.DomainEvents, e => e is PartnerAssessmentRatingRetractedDomainEvent);
    }
}
