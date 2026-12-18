using Ardalis.SmartEnum;
using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke TaskItem repository (AGENTS.md rule #4).</summary>
public sealed class TaskRepository : EfRepository<SrmDbContext, TaskItem>, ITaskRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the statistics aggregates, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public TaskRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<TaskItem?> GetWithTagsAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new TaskByIdSpecification(id), cancellationToken);

    public async Task<IReadOnlyList<TaskItem>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new TasksByIdsSpecification(distinct), cancellationToken);
    }

    public async Task<IReadOnlyList<TaskItem>> ListBySourceNoteIdsAsync(
        IEnumerable<Guid> noteIds, CancellationToken cancellationToken)
    {
        var distinct = noteIds.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new TasksBySourceNoteIdsSpecification(distinct), cancellationToken);
    }

    public async Task<TaskStatisticCounts> GetStatisticsAsync(
        DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        // The scalars share one scan: grouping on a constant collapses the table to a single row of conditional
        // counts. An empty table produces no group at all, hence the null fallback.
        var scalars = await _dbContext.Tasks
            .GroupBy(_ => 1)
            .Select(g => new { Total = g.Count(), Blocked = g.Count(t => t.IsBlocked) })
            .FirstOrDefaultAsync(cancellationToken);

        // Overdue is counted on its own, and that is a translation constraint rather than a preference: the rule
        // arrives as an Expression from the aggregate, and EF cannot splice a predicate held in a variable into a
        // lambda inside another query. Only an inline lambda would work there, which would restate the rule and
        // recreate the duplication TaskItem.OverdueAsOf was introduced to remove. CountAsync takes the expression
        // as-is, so one extra round-trip buys a single definition. Blocked tasks are included, by that rule.
        var overdue = await _dbContext.Tasks.CountAsync(TaskItem.OverdueAsOf(nowUtc), cancellationToken);

        var byStatus = await CountByAsync(t => t.Status, cancellationToken);
        var byPriority = await CountByAsync(t => t.Priority, cancellationToken);
        var byType = await CountByAsync(t => t.TaskTypeId, cancellationToken);
        var byOwnerKind = await CountByOwnerKindAsync(cancellationToken);

        // The tally groups across the link table. No DISTINCT: TaskTags is keyed on the composite (TaskId, TagId),
        // so a task cannot carry the same tag twice and a plain count of link rows is a count of tasks.
        var withTag = await _dbContext.Tasks
            .SelectMany(t => t.Tags.Select(tag => tag.TagId))
            .GroupBy(id => id)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);

        return new TaskStatisticCounts(
            scalars?.Total ?? 0,
            scalars?.Blocked ?? 0,
            overdue,
            byStatus,
            byPriority,
            byType,
            byOwnerKind,
            withTag);
    }

    /// <summary>
    /// The derived owner-kind partition: a database-side CASE over the four reference columns, one of which the
    /// aggregate guarantees is set. Grouping on the expression keeps the work in SQL — materialising the tasks to
    /// bucket them in memory would read the whole table to produce four numbers.
    /// <para>
    /// The bucket keys come from <see cref="TaskOwnerKind"/> rather than from string literals, hoisted into
    /// locals so EF sends them as parameters: the enum owns the names, and a rename cannot leave this projecting
    /// keys the handler no longer recognises.
    /// </para>
    /// </summary>
    private async Task<Dictionary<TaskOwnerKind, int>> CountByOwnerKindAsync(CancellationToken cancellationToken)
    {
        var partner = TaskOwnerKind.Partner.Name;
        var campaign = TaskOwnerKind.Campaign.Name;
        var project = TaskOwnerKind.Project.Name;
        var contact = TaskOwnerKind.Contact.Name;

        var counts = await _dbContext.Tasks
            .GroupBy(t =>
                t.PartnerId != null ? partner
                : t.CampaignId != null ? campaign
                : t.ProjectId != null ? project
                : contact)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return counts.ToDictionary(x => SmartEnum<TaskOwnerKind>.FromName(x.Kind), x => x.Count);
    }

    /// <summary>One partition: group every task by a single-valued property and count. Only the values with rows
    /// come back — seeding the empty members of a closed axis belongs to the response, not to the query.</summary>
    private Task<Dictionary<TKey, int>> CountByAsync<TKey>(
        System.Linq.Expressions.Expression<Func<TaskItem, TKey>> axis, CancellationToken cancellationToken)
        where TKey : notnull =>
        _dbContext.Tasks
            .GroupBy(axis)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);

    public async Task<MineTaskOverview> GetMineOverviewAsync(
        Guid assigneeUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken)
    {
        var mine = _dbContext.Tasks.Where(t => t.AssigneeUserId == assigneeUserId);

        // Open = not yet finished. The two live statuses, named from the SmartEnum so a rename cannot leave a
        // stale literal here.
        var open = mine.Where(t =>
            t.Status == TaskItemStatus.Pending || t.Status == TaskItemStatus.InProgress);

        var openCount = await open.CountAsync(cancellationToken);

        // Overdue reuses the aggregate's predicate — CountAsync takes the Expression as-is (it cannot be spliced
        // into a Where inside another query, hence the separate round-trip; the same constraint the task
        // statistics live with).
        var overdue = await mine.CountAsync(TaskItem.OverdueAsOf(nowUtc), cancellationToken);

        var blocked = await open.CountAsync(t => t.IsBlocked, cancellationToken);

        // Due-soon: open, due from now up to the window end. A task with DueAt >= now is not overdue by the
        // overdue rule, so the two lists never overlap. Count over the full match; the list is truncated.
        var dueSoon = open.Where(t => t.DueAt >= nowUtc && t.DueAt <= dueSoonUntil);
        var dueSoonCount = await dueSoon.CountAsync(cancellationToken);

        // Materialise the handful, then read the SmartEnum names in memory — projecting .Priority.Name /
        // .Status.Name in SQL is not reliably translatable, and only `dueSoonTake` rows come back.
        var rows = await dueSoon
            .OrderBy(t => t.DueAt)
            .Take(dueSoonTake)
            .Select(t => new { t.Id, t.Title, t.DueAt, t.Priority, t.Status })
            .ToListAsync(cancellationToken);

        var dueSoonRows = rows
            .Select(r => new MineTaskDueSoonRow(r.Id, r.Title, r.DueAt, r.Priority.Name, r.Status.Name))
            .ToList();

        // The overdue rows, mirroring dueSoon but for work already past its due date. OverdueAsOf is the same
        // aggregate predicate the `overdue` count uses (a top-level Where accepts the Expression directly),
        // oldest-overdue first, capped at the same take. Names resolved in memory over the handful, like dueSoon.
        var overdueRows = await mine
            .Where(TaskItem.OverdueAsOf(nowUtc))
            .OrderBy(t => t.DueAt)
            .Take(dueSoonTake)
            .Select(t => new { t.Id, t.Title, t.DueAt, t.Priority, t.Status })
            .ToListAsync(cancellationToken);

        var overdueItems = overdueRows
            .Select(r => new MineTaskDueSoonRow(r.Id, r.Title, r.DueAt, r.Priority.Name, r.Status.Name))
            .ToList();

        return new MineTaskOverview(openCount, overdue, blocked, dueSoonCount, dueSoonRows, overdueItems);
    }

    public async Task<IReadOnlyList<MeCalendarRow>> GetMineCalendarAsync(
        Guid assigneeUserId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        // Whole entities, untracked: the overdue rule is an expression that will not splice into a Select, so the
        // window's rows come back and the aggregate answers for itself. The window bounds the read (62 days max).
        var tasks = await _dbContext.Tasks
            .AsNoTracking()
            .Where(t => t.AssigneeUserId == assigneeUserId
                        && t.DueAt >= from
                        && t.DueAt < to
                        && t.Status != TaskItemStatus.Completed
                        && t.Status != TaskItemStatus.Cancelled)
            .ToListAsync(cancellationToken);

        return [.. tasks.Select(t => new MeCalendarRow(
            MeCalendarItemKind.Task, t.Id, t.Title, t.DueAt, MeCalendarDateKind.Due, t.Status.Name,
            t.IsOverdue(nowUtc), t.Priority.Name, t.IsBlocked, IsPaused: null))];
    }
}
