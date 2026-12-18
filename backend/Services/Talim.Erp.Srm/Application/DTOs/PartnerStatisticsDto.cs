namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The partner counts as the application layer carries them: the whole set described, every axis already seeded,
/// ordered and named.
/// <para>
/// The <c>By…</c> members are partitions and sum to <paramref name="Total"/>. The <c>With…</c> members are tallies
/// over multi-valued axes — a partner appears once per value it carries and not at all if it carries none — so
/// their sums bear no arithmetic relation to <paramref name="Total"/>.
/// </para>
/// </summary>
public sealed record PartnerStatisticsDto(
    int Total,
    int Flagged,
    int MouSigned,
    int ApprovedForNewProjects,
    IReadOnlyList<StatisticCountDto> ByStatus,
    IReadOnlyList<StatisticCountDto> ByRiskLevel,
    IReadOnlyList<StatisticCountDto> ByDueDiligenceStatus,
    IReadOnlyList<StatisticCountDto> ByType,
    IReadOnlyList<StatisticCountDto> WithRedFlag,
    IReadOnlyList<StatisticCountDto> WithOperatingCountry);
