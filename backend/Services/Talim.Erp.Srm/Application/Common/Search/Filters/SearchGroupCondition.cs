namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>A nested group, one level only: <see cref="Group"/>'s conditions are all
/// <see cref="SearchFieldCondition"/>s.</summary>
public sealed record SearchGroupCondition(SearchFilter Group) : SearchCondition;
