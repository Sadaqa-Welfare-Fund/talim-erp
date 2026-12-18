using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The risk level follows the score through the one setter that moves it. The invariant under test is that no
/// caller can move one without the other — which is why the derivation lives in the setter and not in a second
/// event handler.
/// </summary>
public class PartnerRiskDerivationTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 22, 12, 0, 0, TimeSpan.Zero);

    private static PartnerAggregate NewPartner()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        partner.ClearDomainEvents();
        return partner;
    }

    [Fact]
    public void NewPartner_IsUnassessed_AndSaysSoWithoutAnEvent()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);

        Assert.Equal(RiskLevel.Unassessed, partner.RiskLevel);
        Assert.Null(partner.AssessmentScore);
        Assert.DoesNotContain(partner.DomainEvents, e => e is PartnerRiskLevelChangedDomainEvent);
    }

    [Fact]
    public void SettingAScore_MovesBothFields_AndRaisesTheTransition()
    {
        var partner = NewPartner();

        partner.SetAssessmentScore(2.80m, Now);

        Assert.Equal(2.80m, partner.AssessmentScore);
        Assert.Equal(RiskLevel.High, partner.RiskLevel);

        var raised = Assert.IsType<PartnerRiskLevelChangedDomainEvent>(Assert.Single(partner.DomainEvents));
        Assert.Equal(RiskLevel.Unassessed, raised.Previous);
        Assert.Equal(RiskLevel.High, raised.Current);
        Assert.Equal(2.80m, raised.Score);
        Assert.Equal(Now, raised.OccurredOnUtc);
    }

    [Fact]
    public void MovingWithinTheSameBand_RaisesNothing()
    {
        var partner = NewPartner();
        partner.SetAssessmentScore(4.10m, Now);
        partner.ClearDomainEvents();

        partner.SetAssessmentScore(4.30m, Now);

        Assert.Equal(4.30m, partner.AssessmentScore);
        Assert.Equal(RiskLevel.Low, partner.RiskLevel);
        Assert.Empty(partner.DomainEvents);
    }

    [Fact]
    public void ClearingTheScore_ReturnsToUnassessed()
    {
        var partner = NewPartner();
        partner.SetAssessmentScore(4.50m, Now);
        partner.ClearDomainEvents();

        partner.SetAssessmentScore(null, Now);

        Assert.Null(partner.AssessmentScore);
        Assert.Equal(RiskLevel.Unassessed, partner.RiskLevel);

        var raised = Assert.IsType<PartnerRiskLevelChangedDomainEvent>(Assert.Single(partner.DomainEvents));
        Assert.Equal(RiskLevel.Low, raised.Previous);
        Assert.Equal(RiskLevel.Unassessed, raised.Current);
        Assert.Null(raised.Score);
    }

    [Theory]
    [InlineData(0.99)]
    [InlineData(5.01)]
    public void OutOfRangeScore_IsStillRejected(decimal score)
    {
        var partner = NewPartner();

        Assert.ThrowsAny<ArgumentException>(() => partner.SetAssessmentScore(score, Now));
    }
}
