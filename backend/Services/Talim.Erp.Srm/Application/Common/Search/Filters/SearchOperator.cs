namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>
/// A filter operator. Which ones a field accepts, and how many values each takes, is the field's business
/// (<see cref="SearchField"/>); whether one is negative (the complement of its positive form, true on rows the field
/// does not apply to) is <see cref="SearchField.IsNegative"/>.
/// </summary>
public enum SearchOperator
{
    In,
    NotIn,
    All,
    IsEmpty,
    IsNotEmpty,
    Is,
    Between,
    Before,
    After,
}

/// <summary>The operators' wire names (<c>in</c>, <c>notIn</c>, <c>all</c>, <c>isEmpty</c>, <c>isNotEmpty</c>,
/// <c>is</c>, <c>between</c>, <c>before</c>, <c>after</c>), parsed case-insensitively as type names are.</summary>
public static class SearchOperatorNames
{
    private static readonly IReadOnlyDictionary<SearchOperator, string> Names = new Dictionary<SearchOperator, string>
    {
        [SearchOperator.In] = "in",
        [SearchOperator.NotIn] = "notIn",
        [SearchOperator.All] = "all",
        [SearchOperator.IsEmpty] = "isEmpty",
        [SearchOperator.IsNotEmpty] = "isNotEmpty",
        [SearchOperator.Is] = "is",
        [SearchOperator.Between] = "between",
        [SearchOperator.Before] = "before",
        [SearchOperator.After] = "after",
    };

    /// <summary>The wire name of <paramref name="op"/>.</summary>
    public static string WireName(this SearchOperator op) => Names[op];

    /// <summary>Resolves a wire name, ignoring case.</summary>
    public static bool TryParse(string? name, out SearchOperator op)
    {
        foreach (var (candidate, wire) in Names)
        {
            if (string.Equals(wire, name, StringComparison.OrdinalIgnoreCase))
            {
                op = candidate;
                return true;
            }
        }

        op = default;
        return false;
    }
}
