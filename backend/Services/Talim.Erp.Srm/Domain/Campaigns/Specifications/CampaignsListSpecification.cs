using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Campaigns.Specifications;

/// <summary>Paged + ordered spec for the campaigns list: the search, status, type membership, the date-overlap
/// window and the archived toggle, plus ordering and the page window. Also serves the total count — Ardalis
/// <c>CountAsync</c> evaluates criteria-only, so counting with this spec ignores the paging and reflects the
/// filter. Every filter lives here for that reason: one the count could not see would make <c>totalCount</c>
/// describe a different query than the page.
/// <para>
/// Nothing here is shared with the campaign statistics: that endpoint takes no filters at all, so there is no
/// second definition of these predicates to keep in step and no drift to guard against.
/// </para></summary>
public sealed class CampaignsListSpecification : Specification<Campaign>
{
    public CampaignsListSpecification(
        string? search,
        CampaignStatus? status,
        IEnumerable<Guid>? campaignTypeIds,
        DateOnly? from,
        DateOnly? to,
        bool includeArchived,
        int pageNumber,
        int pageSize,
        IEnumerable<Guid>? tagIds = null)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Lower-case both sides for a case-insensitive match. BCL string methods, not EF.Functions.ILike,
            // so the Domain spec keeps no EF/Npgsql dependency (enforced by the arch test).
            var term = search.Trim().ToLower();
            Query.Where(c => c.Name.ToLower().Contains(term));
        }

        if (status is not null)
        {
            Query.Where(c => c.Status == status);
        }

        // Archived is hidden unless the caller opts in. Applied only when not already filtering to a specific
        // status — an explicit `status=Archived` should still return archived rows.
        if (!includeArchived && status is null)
        {
            Query.Where(c => c.Status != CampaignStatus.Archived);
        }

        // Type is one per campaign, so this filter ORs — and must. CampaignTypeId is a scalar column: ANDing
        // two type ids is unsatisfiable and would empty every multi-value page. Membership is the only
        // meaningful semantic, the same shape as the partner-type and contact-country filters.
        var types = NonEmpty(campaignTypeIds);
        if (types.Count > 0)
        {
            Query.Where(c => types.Contains(c.CampaignTypeId));
        }

        // Tags AND, unlike the type: a campaign carries many, so each named tag narrows — one EXISTS per distinct
        // tag, through the shared tag core.
        foreach (var carriesTag in TagLinks.CarryingAll<Campaign, CampaignTag>(c => c.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // Date overlap: a campaign matches when its period intersects the window, each bound independent.
        // `from` alone = ends on or after it; `to` alone = starts on or before it; both = the real question.
        // Period is an owned type mapped to StartDate/EndDate columns on the same table, so this is a plain
        // column predicate — an index seek, no join.
        // The window is named in days and the period columns store instants, so each bound is expanded first —
        // `list-date-windows`. Hoisted into locals so the expression trees capture values, not a call EF would
        // have to translate.
        var fromUtc = DayWindow.StartOfDayUtc(from);
        if (fromUtc is not null)
        {
            Query.Where(c => c.Period.EndDate >= fromUtc);
        }

        // The next day's midnight, tested with `<`: a campaign starting at any hour of the day named by `to`
        // intersects a window that includes that day. `<= to` matched only one starting at the instant the day
        // opened, which is not what "campaigns starting on or before this date" means.
        var toUtc = DayWindow.EndOfDayExclusiveUtc(to);
        if (toUtc is not null)
        {
            Query.Where(c => c.Period.StartDate < toUtc);
        }

        Query
            // Name, then id. The index on Name is deliberately non-unique (CampaignConfiguration.cs:48) — two
            // campaigns may share one — so name alone is not a total order and the rows sharing it have no
            // defined relative order between two page requests. Offset paging can then return one of them
            // twice and another never, with both pages the right size and nothing to observe.
            // `paged-query-ordering` states the rule.
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking();
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write.</summary>
    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).Distinct().ToList();
}
