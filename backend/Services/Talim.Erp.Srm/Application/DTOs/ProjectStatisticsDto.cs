namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The project counts as the application layer carries them: the whole portfolio described, every axis already
/// seeded, ordered and named.
/// <para>
/// The <c>By…</c> members are partitions and sum to <paramref name="Total"/>; there is no tally, because every
/// project reference is to-one. <paramref name="Beneficiaries"/> and <paramref name="TargetQuantity"/> are sums of
/// a column rather than counts of rows, and <paramref name="Delayed"/> was computed against
/// <paramref name="GeneratedAt"/>.
/// </para>
/// </summary>
public sealed record ProjectStatisticsDto(
    DateTimeOffset GeneratedAt,
    int Total,
    int Paused,
    int Delayed,
    long Beneficiaries,
    long TargetQuantity,
    IReadOnlyList<StatisticCountDto> ByStatus,
    IReadOnlyList<StatisticCountDto> ByPriority,
    IReadOnlyList<StatisticCountDto> ByType,
    IReadOnlyList<StatisticCountDto> ByCountry);
