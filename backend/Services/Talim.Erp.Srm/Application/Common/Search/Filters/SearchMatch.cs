namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>How a filter's conditions combine (wire <c>all</c> | <c>any</c>): every condition must hold (AND), or
/// at least one (OR).</summary>
public enum SearchMatch
{
    All,
    Any,
}
