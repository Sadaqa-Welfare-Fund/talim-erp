using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

/// <summary>
/// A search page. <see cref="Page"/> is a <see cref="PaginationResult{T}"/> property on purpose: that is what
/// <c>PagedQueryBoundsTests</c> discovers, so the bounds rule provably applies to this query.
/// <para>
/// <see cref="TypeFacets"/> counts every readable type for the same predicate, ignoring the type selection, so the
/// UI can offer the other types; its <c>TotalCount</c> is the sum over the selected readable types.
/// <see cref="IgnoredTypes"/> lists the requested types the caller may not read, in canonical spelling.
/// </para>
/// <para><see cref="Facets"/> are the field facets (status, tags, countries, responsible), over exactly the listed
/// rows (spec §4.4).</para>
/// </summary>
public sealed record SearchRecordsResult(
    PaginationResult<SearchHitDto> Page,
    IReadOnlyList<SearchTypeFacetDto> TypeFacets,
    IReadOnlyList<string> IgnoredTypes,
    SearchFieldFacetsDto Facets);
