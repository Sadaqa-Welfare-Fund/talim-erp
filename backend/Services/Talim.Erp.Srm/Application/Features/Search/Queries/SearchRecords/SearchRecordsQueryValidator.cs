using FluentValidation;
using FluentValidation.Results;
using Talim.Erp.Srm.Application.Common.Search;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

/// <summary>
/// The stateless 400s of the search page (spec §3.2). The 8-token ceiling is not here: it counts tokens of the
/// <em>normalised</em> text, which only the database produces, so the handler checks it.
/// <para>
/// Every rule tolerates nulls in the non-paging members, and none reads <c>ReadableTypes</c>: the paged-query
/// bounds arch test builds the query with defaults for everything but the paging.
/// </para>
/// </summary>
public sealed class SearchRecordsQueryValidator : AbstractValidator<SearchRecordsQuery>
{
    public SearchRecordsQueryValidator()
    {
        // Checked on the raw value before trimming, so padded input never reaches the database.
        RuleFor(q => q.Q)
            .Must(q => q is null || q.Length <= SearchRecordsQuery.MaxRawQueryLength)
            .WithMessage($"The search text must not exceed {SearchRecordsQuery.MaxRawQueryLength} characters including spaces.");

        RuleFor(q => q.Q)
            .Must(q => q is null || q.Trim().Length <= SearchRecordsQuery.MaxQueryLength)
            .WithMessage($"The search text must not exceed {SearchRecordsQuery.MaxQueryLength} characters.");

        // An unknown name is a 400 naming the valid ones, as the overview and the feed do: a misspelt type that
        // silently narrowed to nothing would read as "no matches". A known type the caller cannot read is not an
        // error — the handler drops it and reports it in IgnoredTypes.
        RuleFor(q => q.Types)
            .Must(types => types is null || types.All(SearchTypeSelection.IsKnown))
            .WithMessage(q => SearchTypeSelection.UnknownMessage(q.Types!));

        RuleFor(q => q.Sort)
            .Must(sort => sort is null
                          || string.Equals(sort, SearchRecordsQuery.RelevanceSort, StringComparison.OrdinalIgnoreCase)
                          || string.Equals(sort, SearchRecordsQuery.UpdatedSort, StringComparison.OrdinalIgnoreCase))
            .WithMessage(
                $"Unknown sort. Valid sorts: {SearchRecordsQuery.RelevanceSort}, {SearchRecordsQuery.UpdatedSort}.");

        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);

        // The ranked query ranks every candidate before LIMIT/OFFSET, so depth is work. Computed in long so the
        // product cannot overflow past the ceiling — the same guard the interaction feed applies.
        RuleFor(q => q)
            .Must(q => (long)q.PageNumber * q.PageSize <= SearchRecordsQuery.MaxDepth)
            .WithName(nameof(SearchRecordsQuery.PageNumber))
            .WithMessage(
                $"The requested page is beyond the maximum search depth of {SearchRecordsQuery.MaxDepth} rows. "
                + "Refine the search instead of paging further.");

        // The filter tree's 400s (spec §4.2), each on its own path (Filter.Conditions[2].Values[0]). The parser is
        // the single source of the rules; the handler runs it again for the model.
        RuleFor(q => q.Filter).Custom((filter, context) =>
        {
            var parsed = SearchFilterParser.Parse(filter);
            foreach (var error in parsed.ValidationErrors)
            {
                context.AddFailure(new ValidationFailure(error.Identifier, error.ErrorMessage));
            }
        });
    }
}
