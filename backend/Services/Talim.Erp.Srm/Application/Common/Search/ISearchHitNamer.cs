using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// Turns a page of search rows into hits: one ancestor lookup, then the most specific readable parent per row,
/// then one entity-name lookup over those parents and one user-name lookup over the responsible users. Shared by
/// the search page and the palette so both name a row identically.
/// <para>
/// Parents are chosen before any name is asked for, so a type the caller cannot read is never even looked up —
/// a partner's name cannot reach a caller without <c>srm:partners.read</c>.
/// </para>
/// </summary>
public interface ISearchHitNamer
{
    /// <summary>The hits for <paramref name="rows"/>, in the same order. No rows asks nothing.</summary>
    Task<IReadOnlyList<SearchHitDto>> NameAsync(
        IReadOnlyList<SearchRow> rows,
        IReadOnlyList<SearchToken> tokens,
        IReadOnlyCollection<SrmModule> readable,
        CancellationToken cancellationToken);
}
