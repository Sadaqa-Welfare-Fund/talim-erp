using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Append-and-read repository for the campaign activity log. Writes come from the Campaign domain-event handlers
/// (one row per event); reads serve the per-campaign timeline via the by-campaign specification.
/// </summary>
public interface ICampaignActivityLogRepository
    : IRepository<CampaignActivityLog>, IReadRepository<CampaignActivityLog>
{
    /// <summary>The log's most recent rows across every campaign, newest first, narrowed by
    /// <paramref name="filter"/> and bounded to <paramref name="take"/> rows.
    /// <para>
    /// A bound rather than a page, because the caller merging this with the other logs needs each one's top
    /// <c>pageNumber × pageSize</c> rows to assemble a correct global page. See
    /// <c>CampaignActivityFeedSpecification</c>.
    /// </para></summary>
    Task<IReadOnlyList<CampaignActivityLog>> ListRecentAsync(
        ActivityFeedFilter filter, int take, CancellationToken cancellationToken);

    /// <summary>How many rows match <paramref name="filter"/>, unaffected by any bound — so a composing caller
    /// can report an exact total without fetching every row.</summary>
    Task<int> CountRecentAsync(ActivityFeedFilter filter, CancellationToken cancellationToken);

    /// <summary>The distinct action codes this log holds, unordered.
    /// <para>
    /// Read from the rows rather than from a declared list, which is the whole point: the codes are string
    /// literals passed to the factory at dozens of call sites, so nothing would force a declaration to keep up.
    /// A code recorded but undeclared would be filterable and unlistable; a code declared but never recorded
    /// would be offered and return nothing. Reading the data cannot produce either.
    /// </para></summary>
    Task<IReadOnlyList<string>> ListDistinctActionsAsync(CancellationToken cancellationToken);
}
