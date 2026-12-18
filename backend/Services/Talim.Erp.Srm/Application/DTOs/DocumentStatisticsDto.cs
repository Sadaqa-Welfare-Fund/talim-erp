namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The document counts as the application layer carries them: the visible total and weight, three partitions
/// already seeded and ordered, and the deleted count.
/// <para>
/// Every <c>By…</c> member sums to <paramref name="Total"/>. <paramref name="Deleted"/> takes no part in that
/// arithmetic and contributes nothing to <paramref name="TotalSizeBytes"/>, which covers the visible library
/// only.
/// </para>
/// </summary>
public sealed record DocumentStatisticsDto(
    int Total,
    int Deleted,
    long TotalSizeBytes,
    IReadOnlyList<StatisticCountDto> ByType,
    IReadOnlyList<StatisticCountDto> ByContentType,
    IReadOnlyList<StatisticCountDto> ByOwnerKind);
