namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>A closed-set member as search stores and shows it: <see cref="Name"/> in stored spelling (the wire value
/// and the filter value), <see cref="DisplayName"/> for labels.</summary>
public sealed record SearchNamedValue(string Name, string DisplayName);
