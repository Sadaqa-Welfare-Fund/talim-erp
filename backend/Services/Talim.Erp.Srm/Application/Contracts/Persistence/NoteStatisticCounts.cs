using Talim.Erp.Srm.Domain.Notes.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Every note count, as the database returns them: raw numbers keyed by the value they belong to, with none of
/// the response's decisions applied yet — no seeded members, no ordering.
/// </summary>
/// <param name="Total">Every note a read can see. Retracted notes are excluded, by the module's query filter.</param>
/// <param name="Retracted">Notes marked deleted. Counted <b>outside</b> <paramref name="Total"/> and outside
/// <paramref name="ByOwnerKind"/>: it is a fact about the record, not a subset of the working set, and no sum in
/// this record involves it.</param>
/// <param name="ByOwnerKind">Partition over the derived owner kind — sums to <paramref name="Total"/> because the
/// aggregate guarantees exactly one owner per note.</param>
public sealed record NoteStatisticCounts(
    int Total,
    int Retracted,
    IReadOnlyDictionary<NoteOwnerKind, int> ByOwnerKind);
