namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The task counts as the application layer carries them: the whole board described, every axis already seeded,
/// ordered and named.
/// <para>
/// The <c>By…</c> members are partitions and sum to <paramref name="Total"/>, <c>ByOwnerKind</c> included — it is
/// derived from which owner reference is set, and sums because the aggregate allows exactly one.
/// <paramref name="WithTag"/> is a tally and does not. <paramref name="Blocked"/> and <paramref name="Overdue"/>
/// overlap by design, and <paramref name="Overdue"/> was computed against a particular instant.
/// </para>
/// </summary>
public sealed record TaskStatisticsDto(
    DateTimeOffset GeneratedAt,
    int Total,
    int Blocked,
    int Overdue,
    IReadOnlyList<StatisticCountDto> ByStatus,
    IReadOnlyList<StatisticCountDto> ByPriority,
    IReadOnlyList<StatisticCountDto> ByType,
    IReadOnlyList<StatisticCountDto> ByOwnerKind,
    IReadOnlyList<StatisticCountDto> WithTag);
