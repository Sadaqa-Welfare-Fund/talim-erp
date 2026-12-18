namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The campaign counts behind the list header: <paramref name="Total"/> for the whole filtered set — archived
/// campaigns included, unlike the list's default page — and <paramref name="ByStatus"/> splitting it across the
/// lifecycle, every status present and in status order.
/// <para>
/// <c>Total</c> is derived from the breakdown rather than counted separately, so <c>sum(ByStatus) == Total</c>
/// holds by construction instead of by two queries happening to agree.
/// </para>
/// </summary>
public sealed record CampaignStatisticsDto(int Total, IReadOnlyList<StatisticCountDto> ByStatus);
