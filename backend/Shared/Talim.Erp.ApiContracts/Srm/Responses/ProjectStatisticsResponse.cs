namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The project counts behind the list header and the home dashboard's portfolio card: how many projects there
/// are, how they split across lifecycle, priority, type and country, how many are stalled, and how many people
/// the portfolio is meant to reach.
/// <para>
/// Follows the SRM statistics shape — <c>Total</c>, then scalars, then breakdowns — and reuses
/// <see cref="StatisticCountResponse"/> for every bucket. The endpoint takes no parameters, so this describes
/// every project there is.
/// </para>
///
/// <para><b>Two things here are new to the shape.</b></para>
/// <list type="number">
/// <item><description><paramref name="Beneficiaries"/> and <paramref name="TargetQuantity"/> are <b>sums of a
/// column</b>, not counts of rows. A project recording no value contributes zero rather than being excluded, so
/// dividing either by <paramref name="Total"/> gives a per-project average over the whole
/// portfolio.</description></item>
/// <item><description><paramref name="Delayed"/> depends on <b>when the response was produced</b>. Two callers
/// asking at the same instant agree; the same caller asking tomorrow may not. Anything caching this must account
/// for that.</description></item>
/// </list>
///
/// <para>
/// There is no tally here: every reference a project holds is to-one, so this is the first module whose response
/// carries only partitions. There is also nothing for campaign or partner — both are required on every project,
/// so a scalar counting them would equal <paramref name="Total"/> in every response, and an aggregate reference
/// is never an axis.
/// </para>
/// </summary>
/// <param name="GeneratedAt">The instant <paramref name="Delayed"/> was counted against — the moment this
/// response's clock was read, not the age of the data. The counts come from successive queries and are
/// approximately-now in every dimension; this says what the clock-dependent number <em>means</em>, so a caller
/// can reproduce it from the response alone. Inside the SRM overview it is the one instant the composite read
/// and passed to every module that needed one.</param>
/// <param name="Total">Every project, in any status.</param>
/// <param name="Paused">Projects currently paused. Reported beside <paramref name="ByStatus"/> rather than inside
/// it: a pause is orthogonal to the lifecycle, so a paused project keeps whichever status it held.</param>
/// <param name="Delayed">Projects past their end date while not Completed, Rejected or Cancelled, and not paused.
/// A project with no end date is never delayed, and neither is a paused one — the pause freezes the clock. Same
/// rule the project list applies per row.</param>
/// <param name="Beneficiaries">The <b>sum</b> of beneficiary counts across all projects; projects recording none
/// contribute zero.</param>
/// <param name="TargetQuantity">The <b>sum</b> of target quantities across all projects; projects recording none
/// contribute zero.</param>
/// <param name="ByStatus">Partition over the lifecycle status; carries every member, zero counts included.</param>
/// <param name="ByPriority">Partition over priority; carries every member, zero counts included.</param>
/// <param name="ByType">Partition over the project type catalogue; only types in use, ordered by count
/// descending.</param>
/// <param name="ByCountry">Partition over the country catalogue — one country per project; only countries in use,
/// ordered by count descending.</param>
public sealed record ProjectStatisticsResponse(
    DateTimeOffset GeneratedAt,
    int Total,
    int Paused,
    int Delayed,
    long Beneficiaries,
    long TargetQuantity,
    IReadOnlyList<StatisticCountResponse> ByStatus,
    IReadOnlyList<StatisticCountResponse> ByPriority,
    IReadOnlyList<StatisticCountResponse> ByType,
    IReadOnlyList<StatisticCountResponse> ByCountry);
