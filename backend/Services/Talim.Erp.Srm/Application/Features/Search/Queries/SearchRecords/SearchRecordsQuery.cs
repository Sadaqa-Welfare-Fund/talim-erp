using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

/// <summary>
/// The /search page: one paged list across the selected types, a type facet and a sort (spec §3.1–3.3).
/// <para>
/// <see cref="ReadableTypes"/> is resolved by the endpoint from the caller's permissions, as the overview does; the
/// handler holds no permission logic beyond intersecting it with <see cref="Types"/>. <see cref="Types"/> carries
/// the caller's raw names: an unknown one is a 400 (validator), a known one the caller cannot read is dropped and
/// echoed back in <c>IgnoredTypes</c>. <see cref="LocalUserId"/> resolves the filter's <c>me</c> operand (null =
/// <c>me</c> matches nothing).
/// </para>
/// <para><see cref="Filter"/> is the raw filter tree (spec §4.1); null = no filter. It is validated and parsed by
/// <see cref="SearchFilterParser"/> (every invalid shape is a 400 with its path).</para>
/// </summary>
public sealed record SearchRecordsQuery(
    string? Q,
    IReadOnlyList<string>? Types,
    string? Sort,
    IReadOnlyCollection<SrmModule> ReadableTypes,
    Guid? LocalUserId,
    int PageNumber,
    int PageSize,
    SearchFilterInput? Filter = null)
    : IRequest<Result<SearchRecordsResult>>
{
    /// <summary>The furthest a caller may page, in rows (<c>pageNumber × pageSize</c>): it bounds the OFFSET of a
    /// ranked query that has to rank every candidate first.</summary>
    public const int MaxDepth = 1_000;

    /// <summary>The hard cap on the raw, untrimmed text, so padded input never reaches the database.</summary>
    public const int MaxRawQueryLength = 1_000;

    /// <summary>The longest query text accepted, after trimming.</summary>
    public const int MaxQueryLength = 200;

    /// <summary>The most tokens a normalised query may carry; more is a 400, never a silent truncation.</summary>
    public const int MaxTokens = 8;

    /// <summary>How many buckets each field facet keeps (status, tags, countries, responsible).</summary>
    public const int FacetBuckets = 10;

    public const string RelevanceSort = "relevance";
    public const string UpdatedSort = "updated";
}
