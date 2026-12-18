namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The note counts as the application layer carries them: the visible total, its owner-kind partition already
/// seeded and ordered, and the retracted count.
/// <para>
/// <paramref name="ByOwnerKind"/> sums to <paramref name="Total"/>. <paramref name="Retracted"/> does not
/// participate: it counts notes no read can see, and is neither part of the total nor a subset of it.
/// </para>
/// </summary>
public sealed record NoteStatisticsDto(
    int Total,
    int Retracted,
    IReadOnlyList<StatisticCountDto> ByOwnerKind);
