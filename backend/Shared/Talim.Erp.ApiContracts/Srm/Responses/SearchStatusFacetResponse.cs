namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A status facet bucket: <c>key</c> is the stored status name (usable as a <c>status</c> filter value),
/// <c>displayName</c> its label, <c>count</c> its hits.</summary>
public sealed record SearchStatusFacetResponse(string Key, string DisplayName, int Count);
