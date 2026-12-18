using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Campaign repository (AGENTS.md rule #4).</summary>
public sealed class CampaignRepository : EfRepository<SrmDbContext, Campaign>, ICampaignRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the grouped aggregate, and capturing a primary-constructor parameter that is
    /// also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public CampaignRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<Campaign?> GetWithTagsAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new CampaignByIdSpecification(id), cancellationToken);

    public async Task<IReadOnlyList<Campaign>> ListByIdsAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new CampaignsByIdsSpecification(distinct), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<CampaignStatus, int>> CountByStatusAsync(
        CancellationToken cancellationToken)
    {
        // Straight off the set: statistics take no filters, so there is no specification to apply and no
        // predicate at all — Campaign carries no global query filter, being audited rather than soft-deletable.
        // Status is a SmartEnum stored through a value converter; the GroupBy translates to a GROUP BY, asserted by
        // CampaignStatusGroupingTests because a silent fall back to client evaluation would load the table to
        // count it and nothing would look wrong.
        return await _dbContext.Campaigns
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);
    }

    public async Task<MineCampaignOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken)
    {
        var mine = _dbContext.Campaigns.Where(c => c.ManagerUserId == managerUserId);

        var total = await mine.CountAsync(cancellationToken);

        // Active = not in a terminal status. Campaign's terminal set is Completed/Archived (no Rejected/Cancelled).
        var active = await mine.CountAsync(
            c => c.Status != CampaignStatus.Completed && c.Status != CampaignStatus.Archived,
            cancellationToken);

        // Delayed = the aggregate's own rule, handed to the database (the same tree Campaign.IsDelayed compiles).
        var delayed = await mine.CountAsync(Campaign.DelayedAsOf(nowUtc), cancellationToken);

        // Due-soon: non-terminal, end date within the window. EndDate is non-nullable (every campaign has one);
        // the `>= nowUtc` bound keeps already-ended campaigns out — those are the delayed ones.
        var dueSoon = mine.Where(c =>
            c.Status != CampaignStatus.Completed
            && c.Status != CampaignStatus.Archived
            && c.Period.EndDate >= nowUtc
            && c.Period.EndDate <= dueSoonUntil);

        var dueSoonCount = await dueSoon.CountAsync(cancellationToken);

        var rows = await dueSoon
            .OrderBy(c => c.Period.EndDate)
            .Take(dueSoonTake)
            .Select(c => new { c.Id, c.Name, EndDate = c.Period.EndDate, c.Status })
            .ToListAsync(cancellationToken);

        var dueSoonRows = rows
            .Select(r => new MineCampaignDueSoonRow(r.Id, r.Name, r.EndDate, r.Status.Name))
            .ToList();

        return new MineCampaignOverview(total, active, delayed, dueSoonCount, dueSoonRows);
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
        var campaigns = await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.ManagerUserId == managerUserId
                        && c.Period.EndDate >= from
                        && c.Period.EndDate < to
                        && c.Status != CampaignStatus.Completed
                        && c.Status != CampaignStatus.Archived)
            .ToListAsync(cancellationToken);

        return [.. campaigns.Select(c => new MeCalendarRow(
            MeCalendarItemKind.Campaign, c.Id, c.Name, c.Period.EndDate, MeCalendarDateKind.End, c.Status.Name,
            c.IsDelayed(nowUtc), Priority: null, IsBlocked: null, IsPaused: null))];
    }
}
