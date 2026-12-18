using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The score-to-risk mapping, band by band and on both sides of every boundary. The boundaries are the whole
/// point: the lower bound of each band is inclusive, so 4.00 is Low and 3.99 is Medium.
/// </summary>
public class RiskLevelDerivationTests
{
    [Fact]
    public void NoScore_IsUnassessed() =>
        Assert.Equal(RiskLevel.Unassessed, RiskLevel.ForScore(null));

    [Fact]
    public void Unassessed_SortsBeforeLow() =>
        Assert.True(RiskLevel.Unassessed.Value < RiskLevel.Low.Value);

    [Theory]
    [InlineData(5.00)]
    [InlineData(4.30)]
    [InlineData(4.00)]
    public void FourAndAbove_IsLow(decimal score) =>
        Assert.Equal(RiskLevel.Low, RiskLevel.ForScore(score));

    [Theory]
    [InlineData(3.99)]
    [InlineData(3.50)]
    [InlineData(3.00)]
    public void ThreeToFour_IsMedium(decimal score) =>
        Assert.Equal(RiskLevel.Medium, RiskLevel.ForScore(score));

    [Theory]
    [InlineData(2.99)]
    [InlineData(2.00)]
    public void TwoToThree_IsHigh(decimal score) =>
        Assert.Equal(RiskLevel.High, RiskLevel.ForScore(score));

    [Theory]
    [InlineData(1.99)]
    [InlineData(1.00)]
    public void BelowTwo_IsCritical(decimal score) =>
        Assert.Equal(RiskLevel.Critical, RiskLevel.ForScore(score));
}
