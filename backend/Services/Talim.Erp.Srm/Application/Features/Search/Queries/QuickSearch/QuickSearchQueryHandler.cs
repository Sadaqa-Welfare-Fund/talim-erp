using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;

/// <summary>
/// The palette's search (spec §3.1): the top hits of every readable (and, when named, selected) type by relevance,
/// with each type's count.
/// Same normalise → tokenise → read → name shape as the search page; <see cref="ISearchHitNamer"/> names all
/// groups' rows in one batched pass.
/// </summary>
public sealed class QuickSearchQueryHandler(
    ISearchReadRepository search,
    ISearchHitNamer namer)
    : IRequestHandler<QuickSearchQuery, Result<QuickSearchResult>>
{
    private readonly ISearchReadRepository _search = search;
    private readonly ISearchHitNamer _namer = namer;

    public async ValueTask<Result<QuickSearchResult>> Handle(
        QuickSearchQuery request, CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(request.Q)
            ? null
            : await _search.NormalizeAsync(request.Q, cancellationToken);
        var tokens = normalized is null ? [] : SearchTokenizer.Tokenize(normalized);

        if (tokens.Count > QuickSearchQuery.MaxTokens)
        {
            return Invalid($"The search text must not contain more than {QuickSearchQuery.MaxTokens} words.");
        }

        // The palette never browses: it needs something to match on, and a single character would match half
        // the index. Strength is the tokenizer's own measure (longest letter/digit run).
        if (!tokens.Any(token => token.Strength >= QuickSearchQuery.MinTokenAlphanumerics))
        {
            return Invalid(
                $"The search text must contain a word of at least {QuickSearchQuery.MinTokenAlphanumerics} "
                + "letters or digits.");
        }

        var selection = SearchTypeSelection.Resolve(request.Types, request.ReadableTypes, nameof(QuickSearchQuery.Types));
        if (!selection.IsSuccess)
        {
            return Result<QuickSearchResult>.Invalid([.. selection.ValidationErrors]);
        }

        // Every named type unreadable: nothing to search, and never widened to every type.
        var selected = selection.Value.Selected;
        if (selected is { Count: 0 })
        {
            return Result<QuickSearchResult>.Success(new QuickSearchResult([], 0));
        }

        var criteria = new SearchCriteria(normalized, tokens, request.ReadableTypes, selected, SearchSort.Relevance);
        var groups = await _search.QuickAsync(criteria, request.PerType, cancellationToken);

        // One naming pass over every group's rows, so the lookups are batched across the whole palette.
        var rows = groups.SelectMany(group => group.Rows).ToList();
        var hits = await _namer.NameAsync(rows, tokens, request.ReadableTypes, cancellationToken);

        var mapped = new List<QuickSearchGroupDto>(groups.Count);
        var offset = 0;
        foreach (var group in groups)
        {
            mapped.Add(new QuickSearchGroupDto(
                group.Type.Name, group.Count, [.. hits.Skip(offset).Take(group.Rows.Count)]));
            offset += group.Rows.Count;
        }

        return Result<QuickSearchResult>.Success(new QuickSearchResult(mapped, groups.Sum(group => group.Count)));
    }

    private static Result<QuickSearchResult> Invalid(string message) =>
        Result<QuickSearchResult>.Invalid(new ValidationError
        {
            Identifier = nameof(QuickSearchQuery.Q),
            ErrorMessage = message,
        });
}
