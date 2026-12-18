using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

/// <summary>
/// The search page (spec §3.1–3.3): normalise once, tokenise, resolve the selection against what the caller may
/// read, read one page plus the type facet, then name the page.
/// <para>
/// Names are resolved for the returned page only, through <see cref="ISearchHitNamer"/> (batched; an unreadable
/// type's name is never fetched).
/// </para>
/// <para>The field facets (status, tags, countries, responsible) are read over the same criteria and labelled by
/// <see cref="ISearchFacetNamer"/>.</para>
/// <para>The criteria carry the caller's local user id (the filter's <c>me</c>) and one clock reading (the filter's
/// <c>overdue</c>).</para>
/// </summary>
public sealed class SearchRecordsQueryHandler(
    ISearchReadRepository search,
    ISearchHitNamer namer,
    ISearchFacetNamer facetNamer,
    TimeProvider timeProvider)
    : IRequestHandler<SearchRecordsQuery, Result<SearchRecordsResult>>
{
    private readonly ISearchReadRepository _search = search;
    private readonly ISearchHitNamer _namer = namer;
    private readonly ISearchFacetNamer _facetNamer = facetNamer;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result<SearchRecordsResult>> Handle(
        SearchRecordsQuery request, CancellationToken cancellationToken)
    {
        // First, so an invalid tree costs no database round trip. The validator has normally refused it already;
        // this keeps the handler safe without the pipeline.
        var filter = SearchFilterParser.Parse(request.Filter);
        if (!filter.IsSuccess)
        {
            return Result<SearchRecordsResult>.Invalid([.. filter.ValidationErrors]);
        }

        var normalized = string.IsNullOrWhiteSpace(request.Q)
            ? null
            : await _search.NormalizeAsync(request.Q, cancellationToken);
        var tokens = normalized is null ? [] : SearchTokenizer.Tokenize(normalized);

        // Counted after normalisation, so what is refused is exactly what would have been matched — and refused,
        // never truncated: a silently dropped ninth word would return matches for a different question.
        if (tokens.Count > SearchRecordsQuery.MaxTokens)
        {
            return Result<SearchRecordsResult>.Invalid(new ValidationError
            {
                Identifier = nameof(SearchRecordsQuery.Q),
                ErrorMessage = $"The search text must not contain more than {SearchRecordsQuery.MaxTokens} words.",
            });
        }

        var readable = request.ReadableTypes;
        var selection = SearchTypeSelection.Resolve(request.Types, readable, nameof(SearchRecordsQuery.Types));
        if (!selection.IsSuccess)
        {
            return Result<SearchRecordsResult>.Invalid([.. selection.ValidationErrors]);
        }

        var (selected, ignored) = selection.Value;

        var criteria = new SearchCriteria(
            tokens.Count == 0 ? null : normalized,
            tokens,
            readable,
            selected,
            SortOf(request.Sort, tokens.Count > 0),
            filter.Value,
            request.LocalUserId,
            _timeProvider.GetUtcNow());

        var page = await _search.SearchAsync(criteria, request.PageNumber, request.PageSize, cancellationToken);

        // The facet already holds only readable types; the total is its sum over what was selected, which spares
        // a separate count query (§3.4).
        var totalCount = page.TypeCounts
            .Where(pair => selected is null || selected.Contains(pair.Key))
            .Sum(pair => pair.Value);

        var items = await _namer.NameAsync(page.Rows, tokens, readable, cancellationToken);

        // The field facets describe exactly the listed rows (same criteria), so status is only meaningful — and only
        // computed — when one type is selected (§4.4). The palette never asks for them.
        // Nothing listed, nothing to facet: skip the round trips.
        var facetCounts = totalCount == 0
            ? SearchFacetCounts.Empty
            : await _search.FacetsAsync(criteria, SearchRecordsQuery.FacetBuckets, cancellationToken);
        var fieldFacets = await _facetNamer.NameAsync(
            facetCounts, selected is { Count: 1 } ? selected.First() : null, cancellationToken);

        var facets = page.TypeCounts
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key.Value)
            .Select(pair => new SearchTypeFacetDto(pair.Key.Name, pair.Value))
            .ToList();

        return Result<SearchRecordsResult>.Success(new SearchRecordsResult(
            new PaginationResult<SearchHitDto>(items, totalCount, request.PageNumber, request.PageSize),
            facets,
            [.. ignored.Select(m => m.Name)],
            fieldFacets));
    }

    /// <summary>Relevance when the query has tokens, otherwise updated. An explicit relevance without tokens is
    /// kept: the read side falls back to updated order in browse mode.</summary>
    private static SearchSort SortOf(string? sort, bool hasTokens)
    {
        if (string.Equals(sort, SearchRecordsQuery.UpdatedSort, StringComparison.OrdinalIgnoreCase))
        {
            return SearchSort.Updated;
        }

        if (string.Equals(sort, SearchRecordsQuery.RelevanceSort, StringComparison.OrdinalIgnoreCase))
        {
            return SearchSort.Relevance;
        }

        return hasTokens ? SearchSort.Relevance : SearchSort.Updated;
    }
}
