using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Every task count, as the database returns them: raw numbers keyed by the value they belong to, with none of
/// the response's decisions applied yet — no seeded members, no ordering, no catalogue names.
/// </summary>
/// <param name="Total">Every task, in any status.</param>
/// <param name="Blocked">Tasks currently blocked. Overlaps <paramref name="Overdue"/> by design.</param>
/// <param name="Overdue">Tasks overdue at the instant the count was taken, per the aggregate's one overdue rule —
/// blocked tasks included.</param>
/// <param name="ByStatus">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByPriority">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByType">Partition keyed by TaskTypes row id — sums to <paramref name="Total"/>.</param>
/// <param name="ByOwnerKind">Partition over the derived owner kind — sums to <paramref name="Total"/> because the
/// aggregate guarantees exactly one owner per task.</param>
/// <param name="WithTag">Tally keyed by Tags row id. A task appears once per tag it carries, so this does not sum
/// to <paramref name="Total"/>.</param>
public sealed record TaskStatisticCounts(
    int Total,
    int Blocked,
    int Overdue,
    IReadOnlyDictionary<TaskItemStatus, int> ByStatus,
    IReadOnlyDictionary<TaskItemPriority, int> ByPriority,
    IReadOnlyDictionary<Guid, int> ByType,
    IReadOnlyDictionary<TaskOwnerKind, int> ByOwnerKind,
    IReadOnlyDictionary<Guid, int> WithTag);
