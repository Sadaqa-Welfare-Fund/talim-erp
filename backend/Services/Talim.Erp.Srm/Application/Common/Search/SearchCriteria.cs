using Talim.Erp.Srm.Application.Common.Search.Filters;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>How a search page is ordered. <see cref="Relevance"/> falls back to <see cref="Updated"/> in browse
/// mode (no tokens).</summary>
public enum SearchSort
{
    Relevance,
    Updated,
}

/// <summary>
/// What the read side applies, already resolved by the handler: the normalised query (for the exact-code and
/// similarity ranks), its tokens (all must match; none = browse mode), the types the caller may read and the types
/// the caller asked for.
/// <para>
/// <see cref="SelectedTypes"/> restricts the rows: <c>null</c> = no type filter (every readable type); empty = nothing
/// selected (e.g. every requested type was forbidden), so no rows and no quick groups. It never restricts
/// <c>TypeCounts</c>, which use the same predicate minus the selected-type restriction but always within
/// <see cref="ReadableTypes"/>.
/// </para>
/// <para>Browse mode is exactly <c>Tokens.Count == 0</c>; when there are tokens, <see cref="NormalizedQuery"/> must
/// be non-empty (the repository rejects the inconsistent combination).</para>
/// <para><see cref="Filter"/> is the validated filter tree (spec §4.1–4.2); <c>null</c> = no filter. It restricts the
/// rows and the type counts alike.</para>
/// <para><see cref="LocalUserId"/> resolves the filter's <c>me</c> operand (null = no local user: <c>me</c> matches
/// nothing). <see cref="NowUtc"/> is the one clock reading the filter's <c>overdue</c> field is judged against; the
/// read side requires it whenever <see cref="Filter"/> is set.</para>
/// </summary>
public sealed record SearchCriteria(
    string? NormalizedQuery,
    IReadOnlyList<SearchToken> Tokens,
    IReadOnlyCollection<SrmModule> ReadableTypes,
    IReadOnlyCollection<SrmModule>? SelectedTypes,
    SearchSort Sort,
    SearchFilter? Filter = null,
    Guid? LocalUserId = null,
    DateTimeOffset? NowUtc = null);
