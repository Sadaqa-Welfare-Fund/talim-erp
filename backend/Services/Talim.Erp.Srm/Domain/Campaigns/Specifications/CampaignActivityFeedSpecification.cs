using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;

namespace Talim.Erp.Srm.Domain.Campaigns.Specifications;

/// <summary>
/// A campaign's activity log read <em>across</em> campaigns, newest first — the half of the cross-parent contract
/// this log contributes to a system-wide feed.
/// <para>
/// <strong>A row count, not a page.</strong> Merging several logs into one global page needs the top
/// <c>pageNumber × pageSize</c> rows from each, because a row that is ninth in its own log can still be first
/// globally. Asking each log for <em>its</em> page N returns rows the global page N is not made of — a result
/// that looks right and silently omits rows. So this takes a bound and leaves the offset to the caller doing the
/// merge.
/// </para>
/// <para>
/// Criteria are the shared <see cref="ActivityFeedFilter"/>'s, applied before the bound so a narrowed read
/// returns the most recent <em>matching</em> rows. Ordering is the one the per-parent read already uses,
/// tiebreak included: rows written in one transaction share an <c>OccurredOnUtc</c> exactly, and without the
/// tiebreak a merged, offset-paged feed can show one row twice while another never appears
/// (<c>paged-query-ordering</c>).
/// </para>
/// <para>
/// <strong>Two constructors, and the count uses the one without a bound.</strong> Ardalis would ignore the bound
/// when counting anyway, but a count built from a specification that carries one rests on that behaviour rather
/// than on anything visible at the call site. The criteria-only overload makes the independence structural: there
/// is no bound in it to be ignored, and the two overloads cannot disagree about what matches because only one of
/// them decides.
/// </para>
/// </summary>
public sealed class CampaignActivityFeedSpecification : Specification<CampaignActivityLog>
{
    /// <summary>Criteria only — what a row must satisfy, with no ordering and no bound. For counting.</summary>
    public CampaignActivityFeedSpecification(ActivityFeedFilter filter) =>
        filter.ApplyTo(Query).AsNoTracking();

    /// <summary>The same criteria, ordered newest-first and bounded to <paramref name="take"/> rows.</summary>
    public CampaignActivityFeedSpecification(ActivityFeedFilter filter, int take)
        : this(filter) =>
        Query
            .OrderByDescending(log => log.OccurredOnUtc)
            .ThenByDescending(log => log.Id)
            .Take(take);
}
