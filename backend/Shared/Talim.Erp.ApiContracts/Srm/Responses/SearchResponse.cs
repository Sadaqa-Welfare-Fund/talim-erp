using System.Text.Json.Serialization;

namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The /search page: the <c>PagedResponse</c> fields plus the type facet and the requested types that were
/// dropped because the caller may not read them. <c>totalCount</c> is the sum of the facet over the selected
/// readable types; the facet itself ignores the type selection so the other types can be offered.
/// </summary>
public sealed record SearchResponse(
    IReadOnlyCollection<SearchHitResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    SearchFacetsResponse Facets,
    IReadOnlyList<string> IgnoredTypes);

/// <summary>
/// The facets of a search page (spec §4.4). <c>types</c> ignores the type selection (it shows what each type would
/// contribute); every other facet is computed over exactly the listed rows, top 10 by count. <c>status</c> is absent
/// unless exactly one type is selected and that type has statuses.
/// </summary>
public sealed record SearchFacetsResponse(
    IReadOnlyList<SearchTypeFacetResponse> Types,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<SearchStatusFacetResponse>? Status,
    IReadOnlyList<SearchRefFacetResponse> Tags,
    IReadOnlyList<SearchRefFacetResponse> Countries,
    IReadOnlyList<SearchRefFacetResponse> Responsible);
