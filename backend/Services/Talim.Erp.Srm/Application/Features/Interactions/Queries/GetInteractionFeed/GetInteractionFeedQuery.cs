using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;

/// <summary>
/// The system-wide interaction feed: every activity log's rows, newest first, paged, with an exact total.
/// <para>
/// All four filters are optional and combine. <see cref="EntityTypes"/> empty or absent means every type — and a
/// type it excludes is a log never read, not a log read and discarded.
/// </para>
/// </summary>
public sealed record GetInteractionFeedQuery(
    int PageNumber = 1,
    int PageSize = 20,
    IReadOnlyList<SrmModule>? EntityTypes = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? ActorUserId = null,
    string? Action = null)
    : IRequest<Result<PaginationResult<InteractionFeedItemDto>>>
{
    /// <summary>
    /// The furthest into the feed a caller may page, expressed as rows.
    /// <para>
    /// A second ceiling on top of <c>paged-query-bounds</c>, and it exists because this read is merged rather
    /// than served by one ordered query: assembling global page <c>P</c> at size <c>S</c> requires the top
    /// <c>P × S</c> rows from <em>every</em> log, so the work grows with depth while the answer stays one page.
    /// Refusing beyond a stated depth turns an unbounded cost into a 400 a caller can read, rather than a
    /// request that is served slowly and blamed on the database.
    /// </para>
    /// <para>
    /// A thousand rows is roughly ten pages at the maximum page size and fifty at the default — past anything a
    /// feed is read to; reaching further is what the filters are for.
    /// </para>
    /// </summary>
    public const int MaxDepth = 1_000;

    /// <summary>How many rows each log must contribute for the merge to assemble this page correctly.</summary>
    public int RowsPerLog => PageNumber * PageSize;
}
