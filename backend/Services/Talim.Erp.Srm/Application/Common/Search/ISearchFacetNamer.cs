using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// Labels the field facets: statuses by the type's display name, tags and countries through their catalogue
/// repositories, users through <c>IUserDisplayNameDirectory</c> — one batched lookup each, skipped when the facet is
/// empty. An unresolvable label falls back to the id (statuses: the stored name). Counts and order are kept.
/// </summary>
public interface ISearchFacetNamer
{
    /// <summary>The labelled facets. <paramref name="statusType"/> is the one selected type the status facet
    /// describes (ignored when there is no status facet).</summary>
    Task<SearchFieldFacetsDto> NameAsync(
        SearchFacetCounts counts, SrmModule? statusType, CancellationToken cancellationToken);
}
