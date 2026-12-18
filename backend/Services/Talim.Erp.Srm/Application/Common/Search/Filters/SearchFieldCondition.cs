namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>
/// A validated field condition: the operator is one the field allows, the value count is right for it, and every
/// value is parsed to the field's <see cref="SearchValueKind"/> (a <c>between</c> pair is ordered). Several values
/// always mean any of them.
/// </summary>
public sealed record SearchFieldCondition(SearchField Field, SearchOperator Operator, IReadOnlyList<SearchValue> Values)
    : SearchCondition
{
    /// <summary>True for <c>notIn</c>, <c>isEmpty</c> and <c>is false</c>: the exact complement of the positive
    /// form, so true on rows whose type the field does not apply to (the complement rule).</summary>
    public bool IsNegative => Field.IsNegative(Operator, Values);
}
