namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The campaign counts behind the list header: how many campaigns the supplied filters admit, and how they split
/// across the lifecycle.
/// <para>
/// This is the first instance of the SRM statistics shape, which every module's statistics response follows. A
/// response is assembled from three kinds of member and no others:
/// </para>
/// <list type="number">
/// <item><description><c>Total</c> — mandatory everywhere.</description></item>
/// <item><description>Scalar metrics — flat named numbers for what does not partition the whole (a count of
/// overdue tasks, a total document size). Campaigns has none yet.</description></item>
/// <item><description><c>By&lt;Axis&gt;</c> breakdowns — one <see cref="StatisticCountResponse"/> list per axis
/// the set is partitioned along.</description></item>
/// </list>
/// <para>
/// <paramref name="Total"/> counts every campaign the filters admit, archived ones included, even though the list
/// hides archived rows by default. That keeps <c>sum(ByStatus) == Total</c> true, which in turn keeps every
/// narrower total a client might want — "everything except archived" — derivable by subtraction. A total that
/// silently excluded a state would not be recoverable by any client.
/// </para>
/// <para>
/// <paramref name="ByStatus"/> carries all five <c>CampaignStatus</c> members in status order, including the ones
/// with no rows, so a header renders a stable set of chips without seeding anything itself.
/// </para>
/// <para>
/// The shape evolves additively: new scalars and new breakdowns may appear at any time and are not a breaking
/// change, but a published member is never removed, renamed, or redefined — a metric whose definition changes is
/// published under a new name beside the old one.
/// </para>
/// </summary>
public sealed record CampaignStatisticsResponse(int Total, IReadOnlyList<StatisticCountResponse> ByStatus);
