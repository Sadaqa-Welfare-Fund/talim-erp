using FluentValidation;
using Talim.Erp.Srm.Application.Common.Search;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;

/// <summary>
/// The stateless 400s of the palette search (spec §3.2): <c>q</c> is required and at most 200 characters,
/// <c>perType</c> is 1..10, every <c>types</c> name is a known type. The rules that need the normalised tokens (at most 8, at least one with two
/// alphanumerics) are the handler's.
/// </summary>
public sealed class QuickSearchQueryValidator : AbstractValidator<QuickSearchQuery>
{
    public QuickSearchQueryValidator()
    {
        RuleFor(q => q.Q)
            .Must(q => !string.IsNullOrWhiteSpace(q))
            .WithMessage("The search text is required.");

        // Checked on the raw value before trimming, so padded input never reaches the database.
        RuleFor(q => q.Q)
            .Must(q => q is null || q.Length <= QuickSearchQuery.MaxRawQueryLength)
            .WithMessage($"The search text must not exceed {QuickSearchQuery.MaxRawQueryLength} characters including spaces.");

        RuleFor(q => q.Q)
            .Must(q => q is null || q.Trim().Length <= QuickSearchQuery.MaxQueryLength)
            .WithMessage($"The search text must not exceed {QuickSearchQuery.MaxQueryLength} characters.");

        RuleFor(q => q.PerType).InclusiveBetween(1, QuickSearchQuery.MaxPerType);

        // Same rule as the search page: unknown is a 400, known-but-unreadable is the handler's to drop.
        RuleFor(q => q.Types)
            .Must(types => types is null || types.All(SearchTypeSelection.IsKnown))
            .WithMessage(q => SearchTypeSelection.UnknownMessage(q.Types!));
    }
}
