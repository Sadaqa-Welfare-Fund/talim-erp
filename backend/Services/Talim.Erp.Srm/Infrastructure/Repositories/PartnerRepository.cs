using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

public sealed class PartnerRepository : EfRepository<SrmDbContext, Partner>, IPartnerRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the statistics aggregates, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public PartnerRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<Partner?> GetWithReferencesAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new PartnerByIdSpecification(id), cancellationToken);

    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new PartnersByIdsSpecification([id]), cancellationToken) == 1;

    public Task<bool> IsAssignableToNewProjectsAsync(Guid id, CancellationToken cancellationToken) =>
        AnyAsync(new PartnerAssignableToNewProjectsSpecification(id), cancellationToken);

    // Reuses the same specification as ExistsAsync above: it is criteria-only by design, which is exactly what
    // an { id, name } projection wants — the catalogue links would be loaded and discarded.
    public async Task<IReadOnlyList<Partner>> ListByIdsAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new PartnersByIdsSpecification(distinct), cancellationToken);
    }

    public async Task<PartnerStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        // The scalars share one scan: grouping on a constant collapses the table to a single row of conditional
        // counts (COUNT(*) FILTER (WHERE …) in Postgres), rather than one round-trip per number. An empty table
        // produces no group at all, hence the null fallback — the alternative reads as a bug the first time a
        // fresh environment returns nothing.
        var scalars = await _dbContext.Partners
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Flagged = g.Count(p => p.RedFlags.Any()),
                MouSigned = g.Count(p => p.MouSigned),
                ApprovedForNewProjects = g.Count(p => p.ApprovedForNewProjects),
            })
            .FirstOrDefaultAsync(cancellationToken);

        // One grouped aggregate per axis. Each is a sequential scan of a directory-sized table and no index would
        // help: an aggregate with no WHERE reads every row whatever is indexed, so none is added for these.
        var byStatus = await CountByAsync(p => p.Status, cancellationToken);
        var byRiskLevel = await CountByAsync(p => p.RiskLevel, cancellationToken);
        var byDueDiligence = await CountByAsync(p => p.DueDiligenceStatus, cancellationToken);
        var byType = await CountByAsync(p => p.PartnerTypeId, cancellationToken);

        // The tallies group across the link tables. No DISTINCT: each link table is keyed on the composite
        // (PartnerId, catalogue id), so a partner cannot be linked twice to one value and a plain count of link
        // rows is a count of partners. PartnerTallyGroupingTests pins both halves of that — the grouping runs in
        // SQL, and the pairs are unique.
        var withRedFlag = await _dbContext.Partners
            .SelectMany(p => p.RedFlags.Select(f => f.RedFlagId))
            .GroupBy(id => id)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);

        var withOperatingCountry = await _dbContext.Partners
            .SelectMany(p => p.Countries.Select(c => c.CountryId))
            .GroupBy(id => id)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);

        return new PartnerStatisticCounts(
            scalars?.Total ?? 0,
            scalars?.Flagged ?? 0,
            scalars?.MouSigned ?? 0,
            scalars?.ApprovedForNewProjects ?? 0,
            byStatus,
            byRiskLevel,
            byDueDiligence,
            byType,
            withRedFlag,
            withOperatingCountry);
    }

    /// <summary>One partition: group every partner by a single-valued property and count. Only the values with
    /// rows come back — seeding the empty members of a closed axis belongs to the response, not to the query.
    /// The SmartEnum axes group on a value-converted column, which translates (asserted for the same shape by
    /// <c>CampaignStatusGroupingTests</c>).</summary>
    private Task<Dictionary<TKey, int>> CountByAsync<TKey>(
        System.Linq.Expressions.Expression<Func<Partner, TKey>> axis, CancellationToken cancellationToken)
        where TKey : notnull =>
        _dbContext.Partners
            .GroupBy(axis)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);
}
