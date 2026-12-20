using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface ITaskRepository : IRepository<TaskItem>, IReadRepository<TaskItem>
{
    /// <summary>
    /// Loads a task with its tag link rows — the read every handler returning a full <c>TaskDto</c> needs, and
    /// the only one a full-replace write may use.
    /// <para>
    /// Deliberately not an override of the inherited <c>GetByIdAsync</c>: that resolves to <c>FindAsync</c> and
    /// silently returns the root alone, so a caller that needs the links and forgets gets an empty collection
    /// rather than an error — and <c>SetTags</c> then clears against that emptiness, erasing every tag the task
    /// had. Naming it separately keeps the dependency visible at the call site, the same way
    /// <c>IContactRepository.GetWithReferencesAsync</c> does.
    /// </para>
    /// </summary>
    Task<TaskItem?> GetWithTagsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Loads a set of tasks in one query, for a read that references them and needs their titles. Set-based
    /// for the usual reason: a page of notes may name many tasks, and resolving them one at a time would put a
    /// query per row behind a list.
    /// <para>
    /// Carries no tag links, unlike <see cref="GetWithTagsAsync"/>. Its callers project a label, never write
    /// back, so loading the links would be a join with no reader.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<TaskItem>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Loads the tasks a set of notes caused — the follow-ups, found by the note that wrote them rather than by
    /// their own ids. Set-based for <see cref="ListByIdsAsync"/>'s reason: a page of notes resolves every
    /// follow-up in one query, never one per row.
    /// <para>
    /// A note has at most one follow-up today, but nothing here assumes it: the result is a flat list, and the
    /// caller decides what more than one per note would mean. Encoding the cardinality as a dictionary return
    /// would make a later change to it a change to this signature.
    /// </para>
    /// <para>
    /// Carries no tag links, like <see cref="ListByIdsAsync"/> and for the same reason — its caller projects a
    /// reference, never writes back.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<TaskItem>> ListBySourceNoteIdsAsync(
        IEnumerable<Guid> noteIds, CancellationToken cancellationToken);

    /// <summary>
    /// Every task statistic in one call: the scalars, the four partitions and the tag tally, each computed by the
    /// database.
    /// <para>
    /// One method rather than one per axis, as the partner, contact and project statistics are. The instant is a
    /// parameter for the reason the project one takes it: the handler owns the <c>TimeProvider</c>, and a test
    /// can then count overdue work at a chosen moment. The overdue rule itself is the aggregate's — this hands
    /// <c>TaskItem.OverdueAsOf</c> to the database, so the count, the list filter and the per-row flag cannot
    /// diverge.
    /// </para>
    /// <para>
    /// Takes no filter because task statistics take no parameters. TaskItem is audited rather than
    /// soft-deletable, so there is no query filter in play either.
    /// </para>
    /// </summary>
    Task<TaskStatisticCounts> GetStatisticsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The current user's task dashboard: how much of their work is open, overdue and blocked, and the next few
    /// items due within the window. Scoped to <paramref name="assigneeUserId"/>. The overdue count reuses
    /// <c>TaskItem.OverdueAsOf</c> so it cannot diverge from the board's; the due-soon list is materialised and
    /// its SmartEnum names resolved in memory, since only a handful of rows come back.
    /// </summary>
    Task<MineTaskOverview> GetMineOverviewAsync(
        Guid assigneeUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken);

    /// <summary>
    /// The current user's calendar tasks: assigned to <paramref name="assigneeUserId"/>, due inside the half-open
    /// window <c>[from, to)</c>, neither Completed nor Cancelled. Loaded untracked and mapped in memory, so
    /// <c>IsOverdue</c> is <c>TaskItem.IsOverdue(nowUtc)</c> itself rather than a restatement of it.
    /// </summary>
    Task<IReadOnlyList<MeCalendarRow>> GetMineCalendarAsync(
        Guid assigneeUserId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);
}
