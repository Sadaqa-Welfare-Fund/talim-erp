namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>One condition of a <see cref="SearchFilter"/>: a <see cref="SearchFieldCondition"/> or a
/// <see cref="SearchGroupCondition"/>. A closed set: switch on the concrete type.</summary>
public abstract record SearchCondition
{
    private protected SearchCondition()
    {
    }
}
