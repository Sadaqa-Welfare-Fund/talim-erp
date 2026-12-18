using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Domain.Projects.Specifications;

/// <summary>Paged + ordered list of projects with search (code/title), single-valued reference membership
/// filters, status/priority, and a date-overlap on the period. Shared by page and count.</summary>
public sealed class ProjectsListSpecification : Specification<Project>
{
    public ProjectsListSpecification(
        string? search,
        ProjectStatus? status,
        ProjectPriority? priority,
        IEnumerable<Guid>? campaignIds,
        IEnumerable<Guid>? partnerIds,
        IEnumerable<Guid>? countryIds,
        IEnumerable<Guid>? projectTypeIds,
        DateOnly? from,
        DateOnly? to,
        int pageNumber,
        int pageSize,
        IEnumerable<Guid>? tagIds = null)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            Query.Where(p => p.Code.ToLower().Contains(term) || p.Title.ToLower().Contains(term));
        }

        if (status is not null)
        {
            Query.Where(p => p.Status == status);
        }

        if (priority is not null)
        {
            Query.Where(p => p.Priority == priority);
        }

        Membership(campaignIds, ids => p => ids.Contains(p.CampaignId));
        Membership(partnerIds, ids => p => ids.Contains(p.PartnerId));
        Membership(countryIds, ids => p => ids.Contains(p.CountryId));
        Membership(projectTypeIds, ids => p => ids.Contains(p.ProjectTypeId));

        // Tags AND, unlike the memberships above: a project carries many, so each named tag narrows — one EXISTS
        // per distinct tag, through the shared tag core.
        foreach (var carriesTag in TagLinks.CarryingAll<Project, ProjectTag>(p => p.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // The window is named in days and the period columns store instants, so each bound is expanded before
        // it is compared — `list-date-windows`. Hoisted into locals so the expression trees capture the
        // computed values rather than a call EF would have to translate.
        var fromUtc = DayWindow.StartOfDayUtc(from);
        if (fromUtc is not null)
        {
            // An ongoing project (no end) is open-ended, so it always overlaps a `from` lower bound.
            Query.Where(p => p.Period.EndDate == null || p.Period.EndDate >= fromUtc);
        }

        // The next day's midnight, tested with `<`: a project starting at any hour of the day named by `to`
        // overlaps a window that includes that day. `<= to` matched only a project starting at the instant the
        // day opened, which excluded almost every project the caller meant to include.
        var toUtc = DayWindow.EndOfDayExclusiveUtc(to);
        if (toUtc is not null)
        {
            Query.Where(p => p.Period.StartDate < toUtc);
        }

        // Code, then id. `Code` is uniquely indexed (ProjectConfiguration.cs:26), so the tiebreak here decides
        // nothing — and it is required anyway. The rule `paged-query-ordering` states is "the last ordering key
        // is the id", without an exception for already-unique keys, because an exception could only be checked
        // by reading the persistence configuration from a layer that should not have to, and would go stale
        // silently the day an unrelated change dropped the `IsUnique()`. A comparison that never fires is the
        // cheaper half of that trade.
        Query.OrderBy(p => p.Code).ThenBy(p => p.Id).Skip((pageNumber - 1) * pageSize).Take(pageSize).AsNoTracking();
    }

    private void Membership(IEnumerable<Guid>? ids, Func<List<Guid>, System.Linq.Expressions.Expression<Func<Project, bool>>> build)
    {
        var set = (ids ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (set.Count > 0)
        {
            Query.Where(build(set));
        }
    }
}
