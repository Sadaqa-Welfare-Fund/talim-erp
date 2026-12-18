using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

public sealed class ProjectRepository : EfRepository<SrmDbContext, Project>, IProjectRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the statistics aggregates, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public ProjectRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<Project?> GetWithTagsAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new ProjectByIdSpecification(id), cancellationToken);

    public async Task<IReadOnlyList<Project>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new ProjectsByIdsSpecification(distinct), cancellationToken);
    }

    public async Task<ProjectStatisticCounts> GetStatisticsAsync(
        DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        // The scalars and both sums share one scan: grouping on a constant collapses the table to a single row of
        // conditional counts and sums (COUNT(*) FILTER / SUM in Postgres). An empty table produces no group at
        // all, hence the null fallback — without it a fresh environment answers 500 where it should answer
        // "nothing yet". The sums coalesce nulls to zero so every project has a value and `total` stays a usable
        // denominator, and they accumulate in long: a sum of int columns is not bounded by int.
        var scalars = await _dbContext.Projects
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Paused = g.Count(p => p.IsPaused),
                Beneficiaries = g.Sum(p => (long)(p.BeneficiaryCount ?? 0)),
                TargetQuantity = g.Sum(p => (long)(p.TargetQty ?? 0)),
            })
            .FirstOrDefaultAsync(cancellationToken);

        // Delay is counted on its own, and that is a translation constraint rather than a preference: the rule
        // arrives as an Expression from the domain, and EF cannot splice a predicate held in a variable into a
        // lambda inside another query — only an inline lambda would work there, which would mean restating the
        // rule and reintroducing exactly the drift Project.DelayedAsOf exists to prevent. CountAsync takes the
        // expression as-is, so one extra round-trip buys a single definition of the rule.
        var delayed = await _dbContext.Projects.CountAsync(Project.DelayedAsOf(nowUtc), cancellationToken);

        // One grouped aggregate per axis. No index would help any of them: an aggregate with no WHERE reads every
        // row whatever is indexed, which is why this change adds none.
        var byStatus = await CountByAsync(p => p.Status, cancellationToken);
        var byPriority = await CountByAsync(p => p.Priority, cancellationToken);
        var byType = await CountByAsync(p => p.ProjectTypeId, cancellationToken);
        var byCountry = await CountByAsync(p => p.CountryId, cancellationToken);

        return new ProjectStatisticCounts(
            scalars?.Total ?? 0,
            scalars?.Paused ?? 0,
            delayed,
            scalars?.Beneficiaries ?? 0,
            scalars?.TargetQuantity ?? 0,
            byStatus,
            byPriority,
            byType,
            byCountry);
    }

    /// <summary>One partition: group every project by a single-valued property and count. Only the values with
    /// rows come back — seeding the empty members of a closed axis belongs to the response, not to the query.</summary>
    private Task<Dictionary<TKey, int>> CountByAsync<TKey>(
        System.Linq.Expressions.Expression<Func<Project, TKey>> axis, CancellationToken cancellationToken)
        where TKey : notnull =>
        _dbContext.Projects
            .GroupBy(axis)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);

    public async Task<MineProjectOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken)
    {
        var mine = _dbContext.Projects.Where(p => p.ManagerUserId == managerUserId);

        var total = await mine.CountAsync(cancellationToken);

        // Active = not in a terminal status. Named from the SmartEnum so a rename cannot strand a literal.
        var active = await mine.CountAsync(
            p => p.Status != ProjectStatus.Completed
                 && p.Status != ProjectStatus.Rejected
                 && p.Status != ProjectStatus.Cancelled,
            cancellationToken);

        // Delayed reuses the aggregate predicate (which already excludes paused and terminal projects).
        var delayed = await mine.CountAsync(Project.DelayedAsOf(nowUtc), cancellationToken);

        // Due-soon: non-terminal, end date within the window. EndDate is nullable (ongoing projects have none);
        // the `>= nowUtc` bound also keeps already-ended projects out of this list — those are the delayed ones.
        var dueSoon = mine.Where(p =>
            p.Status != ProjectStatus.Completed
            && p.Status != ProjectStatus.Rejected
            && p.Status != ProjectStatus.Cancelled
            && p.Period.EndDate != null
            && p.Period.EndDate >= nowUtc
            && p.Period.EndDate <= dueSoonUntil);

        var dueSoonCount = await dueSoon.CountAsync(cancellationToken);

        var rows = await dueSoon
            .OrderBy(p => p.Period.EndDate)
            .Take(dueSoonTake)
            .Select(p => new { p.Id, p.Title, EndDate = p.Period.EndDate!.Value, p.Status })
            .ToListAsync(cancellationToken);

        var dueSoonRows = rows
            .Select(r => new MineProjectDueSoonRow(r.Id, r.Title, r.EndDate, r.Status.Name))
            .ToList();

        return new MineProjectOverview(total, active, delayed, dueSoonCount, dueSoonRows);
    }

    public async Task<IReadOnlyList<MeCalendarRow>> GetMineCalendarAsync(
        Guid managerUserId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        // Whole entities, untracked (Period is owned and loads with the root): the delayed rule is an expression
        // that will not splice into a Select, so the window's rows come back and the aggregate answers for itself.
        var projects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => p.ManagerUserId == managerUserId
                        && p.Period.EndDate != null
                        && p.Period.EndDate >= from
                        && p.Period.EndDate < to
                        && p.Status != ProjectStatus.Completed
                        && p.Status != ProjectStatus.Rejected
                        && p.Status != ProjectStatus.Cancelled)
            .ToListAsync(cancellationToken);

        return [.. projects.Select(p => new MeCalendarRow(
            MeCalendarItemKind.Project, p.Id, p.Title, p.Period.EndDate!.Value, MeCalendarDateKind.End,
            p.Status.Name, p.IsDelayed(nowUtc), Priority: null, IsBlocked: null, p.IsPaused))];
    }
}
