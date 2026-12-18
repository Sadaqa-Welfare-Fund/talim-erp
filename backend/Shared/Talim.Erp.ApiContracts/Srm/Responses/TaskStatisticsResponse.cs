namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The task counts behind the board header and the home dashboard's work card: how much work exists, in what
/// state, at what priority, of what type, hanging off what kind of thing, tagged how — and how much of it is
/// stuck or late.
/// <para>
/// Follows the SRM statistics shape — <c>Total</c>, then scalars, then breakdowns — and reuses
/// <see cref="StatisticCountResponse"/> for every bucket. The endpoint takes no parameters, so this describes
/// every task there is.
/// </para>
///
/// <para><b><paramref name="Blocked"/> and <paramref name="Overdue"/> overlap, deliberately.</b> A blocked task
/// past its due date is counted in both. The project statistics exclude a paused project from `delayed` because
/// a pause is a decision to stop the work and stop being judged for it; a block is an impediment nobody chose,
/// and a task that is both blocked and late is the most urgent thing on a board rather than the quietest. Do not
/// reconcile the two counts — neither is wrong.</para>
///
/// <para><b><paramref name="Overdue"/> depends on when the response was produced.</b> Two callers asking at the
/// same instant agree; the same caller asking tomorrow may not.</para>
///
/// <para>
/// There is nothing here for the assignee. A user is an aggregate, so it cannot be an axis, and every task is
/// required to have one, so a scalar would equal <paramref name="Total"/> — the list filters by assignee, this
/// deliberately does not.
/// </para>
/// </summary>
/// <param name="GeneratedAt">The instant <paramref name="Overdue"/> was counted against — the moment this
/// response's clock was read, not the age of the data. It says what the clock-dependent number <em>means</em>, so
/// a caller can reproduce it from the response alone. Inside the SRM overview it is the one instant the composite
/// read and passed to every module that needed one.</param>
/// <param name="Total">Every task, in any status.</param>
/// <param name="Blocked">Tasks currently blocked.</param>
/// <param name="Overdue">Tasks whose due moment has passed while they are neither Completed nor Cancelled.
/// Blocked tasks are included.</param>
/// <param name="ByStatus">Partition over the lifecycle status; carries every member, zero counts included.</param>
/// <param name="ByPriority">Partition over priority; carries every member, zero counts included.</param>
/// <param name="ByType">Partition over the task type catalogue; only types in use, ordered by count
/// descending.</param>
/// <param name="ByOwnerKind">Partition over <b>what kind of thing</b> owns the task — Partner, Campaign, Project,
/// Contact, in that order, all four always present. Derived rather than stored: a task holds four nullable
/// reference columns and the aggregate guarantees exactly one is set, which is what makes this sum to
/// <paramref name="Total"/>. It buckets kinds, not owners: there is no breakdown by which partner or which
/// project, and there will not be — those grow with the business.</param>
/// <param name="WithTag">Tally over the tags carried; a task appears once per tag and not at all if it has none,
/// so these counts bear no arithmetic relation to <paramref name="Total"/>.</param>
public sealed record TaskStatisticsResponse(
    DateTimeOffset GeneratedAt,
    int Total,
    int Blocked,
    int Overdue,
    IReadOnlyList<StatisticCountResponse> ByStatus,
    IReadOnlyList<StatisticCountResponse> ByPriority,
    IReadOnlyList<StatisticCountResponse> ByType,
    IReadOnlyList<StatisticCountResponse> ByOwnerKind,
    IReadOnlyList<StatisticCountResponse> WithTag);
