namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// One criterion's ratings for one partner, as the database returns them: the raw mean and the number of
/// ratings behind it, with none of the response's decisions applied — no name, no ordering, no rounding, and
/// no notion of whether the criterion can still be rated.
/// <para>
/// Only criteria that have at least one live rating appear. A criterion nobody has rated produces no group and
/// is therefore absent, which is correct rather than incomplete: an unrated criterion contributes nothing to
/// the arithmetic — it is not a zero, and it does not enlarge the divisor. Listing it beside the rated ones is
/// the handler's job, not this query's.
/// </para>
/// <para>
/// Retracted ratings never reach here: the global soft-delete filter removes them before the aggregate sees
/// them, which is why nothing downstream mentions retraction.
/// </para>
/// </summary>
/// <param name="AssessmentCriterionId">The criterion the ratings were given against.</param>
/// <param name="AverageScore">Unrounded arithmetic mean of every live rating for the pair.</param>
/// <param name="RatingCount">How many live ratings that mean rests on.</param>
public sealed record CriterionRatingAggregate(
    Guid AssessmentCriterionId,
    decimal AverageScore,
    int RatingCount);
