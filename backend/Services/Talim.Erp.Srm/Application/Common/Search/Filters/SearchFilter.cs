namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>
/// The validated filter tree of the search page (spec §4.1): never empty, at most one level of groups, at most
/// <see cref="MaxFieldConditions"/> field conditions in all (group children included) and at most
/// <see cref="MaxValues"/> values per condition.
/// </summary>
public sealed record SearchFilter(SearchMatch Match, IReadOnlyList<SearchCondition> Conditions)
{
    /// <summary>The most field conditions a filter may hold, counting those inside groups.</summary>
    public const int MaxFieldConditions = 20;

    /// <summary>The most values one condition may hold.</summary>
    public const int MaxValues = 50;
}
