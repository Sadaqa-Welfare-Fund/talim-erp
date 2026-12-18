using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The one definition of the score, tested without a database. Everything that reads or stores a partner's
/// score goes through this, so these cases are the contract both the endpoint and the column are held to.
/// </summary>
public class PartnerAssessmentScoreCalculatorTests
{
    private static CriterionRatingAggregate Aggregate(decimal average, int count = 1) =>
        new(Guid.NewGuid(), average, count);

    [Fact]
    public void NoAggregates_IsNull_NotZero()
    {
        Assert.Null(PartnerAssessmentScoreCalculator.Calculate([]));
    }

    [Fact]
    public void OneCriterion_IsItsOwnMean()
    {
        Assert.Equal(4.00m, PartnerAssessmentScoreCalculator.Calculate([Aggregate(4m, 7)]));
    }

    /// <summary>The macro property, which is the whole reason this is not a plain average of ratings: ten 5s
    /// and one 1 give 3.00, not 4.64. A criterion does not gain weight by being rated more often.</summary>
    [Fact]
    public void CriteriaWeighEqually_RegardlessOfRatingVolume()
    {
        var score = PartnerAssessmentScoreCalculator.Calculate([Aggregate(5m, 10), Aggregate(1m, 1)]);

        Assert.Equal(3.00m, score);
    }

    [Fact]
    public void RoundsAtBothSteps()
    {
        // 10/3 → 3.33 per criterion; 3.33 and 5.00 → 4.165 → 4.17 overall.
        var score = PartnerAssessmentScoreCalculator.Calculate([Aggregate(10m / 3m), Aggregate(5m)]);

        Assert.Equal(4.17m, score);
    }

    /// <summary>Rounding a criterion's mean before averaging is what keeps the published total reproducible
    /// from the published breakdown — a reader adding up the listed averages must reach the same number.</summary>
    [Fact]
    public void OverallIsReproducibleFromTheRoundedBreakdown()
    {
        var aggregates = new[] { Aggregate(10m / 3m), Aggregate(14m / 3m), Aggregate(1m) };

        var listed = aggregates.Select(a => PartnerAssessmentScoreCalculator.RoundScore(a.AverageScore)).ToList();
        var byHand = PartnerAssessmentScoreCalculator.RoundScore(listed.Average());

        Assert.Equal(byHand, PartnerAssessmentScoreCalculator.Calculate(aggregates));
    }

    [Theory]
    [InlineData(1, 1.00)]
    [InlineData(5, 5.00)]
    public void BoundsOfTheScaleSurviveTheFold(int average, double expected)
    {
        Assert.Equal((decimal)expected, PartnerAssessmentScoreCalculator.Calculate([Aggregate(average)]));
    }

    [Fact]
    public void RoundsHalfAwayFromZero()
    {
        Assert.Equal(3.35m, PartnerAssessmentScoreCalculator.RoundScore(3.345m));
    }
}
