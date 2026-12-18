namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The partner counts behind the list header and the home dashboard's partner card: how many partners there are,
/// how the portfolio splits across the axes that matter, and where the governance gates stand.
/// <para>
/// Follows the SRM statistics shape — <c>Total</c>, then scalars, then breakdowns — and reuses
/// <see cref="StatisticCountResponse"/> for every bucket. The endpoint takes no parameters, so this response
/// describes every partner there is.
/// </para>
///
/// <para><b>What sums and what does not.</b> The prefix says which:</para>
/// <list type="bullet">
/// <item><description><c>By…</c> is a <b>partition</b> — every partner falls in exactly one bucket, so its counts
/// sum to <paramref name="Total"/>.</description></item>
/// <item><description><c>With…</c> is a <b>tally</b> over a multi-valued axis — a partner appears once per value
/// it carries and not at all if it carries none. Its counts bear no arithmetic relation to
/// <paramref name="Total"/>: they may sum above it, below it, or to it by coincidence. Computing a percentage of
/// <paramref name="Total"/> from one of these is wrong, and wrong in a way that looks right.</description></item>
/// </list>
///
/// <para>
/// The scalars name the positive case only — <paramref name="MouSigned"/>, not a pair with its complement. The
/// complement is <paramref name="Total"/> minus it.
/// </para>
/// </summary>
/// <param name="Total">Every partner, in any status.</param>
/// <param name="Flagged">Partners carrying at least one red flag, counted once however many they carry. Distinct
/// from <paramref name="WithRedFlag"/>, which counts partner-flag pairs: this answers "how much of the portfolio
/// is problematic", that one answers "which problems recur".</param>
/// <param name="MouSigned">Partners whose MoU is signed.</param>
/// <param name="ApprovedForNewProjects">Partners currently approved for new projects. Independent of
/// <paramref name="ByDueDiligenceStatus"/> — approval is an operational gate that can be revoked while the
/// due-diligence assessment still reads Approved.</param>
/// <param name="ByStatus">Partition over the lifecycle status; carries every member, zero counts included.</param>
/// <param name="ByRiskLevel">Partition over the risk level; carries every member, zero counts included.</param>
/// <param name="ByDueDiligenceStatus">Partition over the due-diligence assessment; carries every member, zero
/// counts included.</param>
/// <param name="ByType">Partition over the partner type catalogue; carries only types in use, ordered by count
/// descending.</param>
/// <param name="WithRedFlag">Tally over the red flags carried; only flags in use, ordered by count
/// descending.</param>
/// <param name="WithOperatingCountry">Tally over the countries partners operate in — the same reference the
/// list's country filter uses, not the head-office country on the address; only countries in use, ordered by
/// count descending.</param>
public sealed record PartnerStatisticsResponse(
    int Total,
    int Flagged,
    int MouSigned,
    int ApprovedForNewProjects,
    IReadOnlyList<StatisticCountResponse> ByStatus,
    IReadOnlyList<StatisticCountResponse> ByRiskLevel,
    IReadOnlyList<StatisticCountResponse> ByDueDiligenceStatus,
    IReadOnlyList<StatisticCountResponse> ByType,
    IReadOnlyList<StatisticCountResponse> WithRedFlag,
    IReadOnlyList<StatisticCountResponse> WithOperatingCountry);
