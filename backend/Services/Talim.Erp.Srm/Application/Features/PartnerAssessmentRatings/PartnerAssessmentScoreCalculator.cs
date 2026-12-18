using Talim.Erp.Srm.Application.Contracts.Persistence;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings;

/// <summary>
/// The one definition of a partner's assessment score. Pure — no repository, no context, no I/O — so the read
/// endpoint and the stored column call the same code rather than two implementations of the same sentence.
/// <para>
/// That is not a stylistic preference. The product this replaces carried a score column written with
/// <c>±1</c> at three call sites and <c>±5</c> at two more, consumed by an engine that ignored the column and
/// computed a third number of its own, with a batch script to repair the drift. Two formulas for one value is
/// the defect the whole feature is designed against, and this file is where it is prevented.
/// </para>
/// <para>
/// <strong>Macro, not micro.</strong> Each criterion contributes once, however many ratings stand behind it —
/// the mean of the per-criterion means, not the mean of every rating. Averaging the ratings would weight a
/// criterion by how often somebody happened to rate it, which is a weighting nobody chose and which drifts
/// with usage.
/// </para>
/// <para>
/// Each criterion's mean is rounded before it is averaged, so the total a caller sees is reproducible by hand
/// from the breakdown the same response carries.
/// </para>
/// </summary>
public static class PartnerAssessmentScoreCalculator
{
    /// <summary>The value exists to be displayed and compared; precision beyond this publishes noise as
    /// signal.</summary>
    public const int ScoreDecimals = 2;

    /// <summary>Rounds one criterion's mean. Applied before the macro average so the published breakdown and
    /// the published total are consistent to the last digit.</summary>
    public static decimal RoundScore(decimal value) =>
        Math.Round(value, ScoreDecimals, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Folds a partner's per-criterion aggregates into one overall score, or <c>null</c> when there are none.
    /// <para>
    /// <c>null</c> rather than <c>0</c> is deliberate and load-bearing: zero is a score somebody gave — and is
    /// not even in the 1–5 range — while absent is nobody having given one. A criterion with no ratings never
    /// reaches here at all, so it neither contributes a zero nor enlarges the divisor, which is what keeps
    /// adding a criterion to a partner type from silently lowering every partner of that type.
    /// </para>
    /// </summary>
    public static decimal? Calculate(IReadOnlyList<CriterionRatingAggregate> aggregates)
    {
        if (aggregates.Count == 0)
        {
            return null;
        }

        return RoundScore(aggregates.Select(a => RoundScore(a.AverageScore)).Average());
    }
}
