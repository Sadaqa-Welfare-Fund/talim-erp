using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;

/// <summary>
/// The palette's search: the top <see cref="PerType"/> hits of every readable type, plus each type's count
/// (spec §3.1). <see cref="ReadableTypes"/> is resolved by the endpoint from the caller's permissions.
/// <see cref="Types"/> narrows the search with the page's rules: absent or empty = every readable type, an unknown
/// name is a 400 on <c>Types</c>, a known one the caller cannot read is dropped (the palette reports no ignored
/// types; when every named type is unreadable there are no groups).
/// </summary>
public sealed record QuickSearchQuery(
    string? Q, int PerType, IReadOnlyCollection<SrmModule> ReadableTypes, IReadOnlyList<string>? Types = null)
    : IRequest<Result<QuickSearchResult>>
{
    public const int DefaultPerType = 5;
    public const int MaxPerType = 10;

    /// <summary>The hard cap on the raw, untrimmed text, so padded input never reaches the database.</summary>
    public const int MaxRawQueryLength = 1_000;

    /// <summary>The longest query text accepted, after trimming (the same ceiling as the search page).</summary>
    public const int MaxQueryLength = 200;

    /// <summary>The most tokens a normalised query may carry (the same ceiling as the search page).</summary>
    public const int MaxTokens = 8;

    /// <summary>A query must carry at least one token with this many letters or digits: the palette does not
    /// search on a single character.</summary>
    public const int MinTokenAlphanumerics = 2;
}
