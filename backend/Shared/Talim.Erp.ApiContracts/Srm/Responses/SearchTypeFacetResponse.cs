namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A type facet bucket: <c>key</c> is the type name, <c>count</c> its hits for the same query. Types the
/// caller cannot read, or with no hit, are absent.</summary>
public sealed record SearchTypeFacetResponse(string Key, int Count);
