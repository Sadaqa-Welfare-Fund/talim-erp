namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One city to create. The country is not on the item — it comes from the route, so a city without
/// one is unrepresentable.</summary>
public sealed record CreateCityItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of cities for the country named in the route. Names
/// already present under that country and in-payload duplicates are skipped server-side.</summary>
public sealed class CreateCitiesRequest : List<CreateCityItem>;

/// <summary>Full-replace of a city's editable fields. The country is absent by design: a city cannot be
/// moved to another country.</summary>
public sealed record UpdateCityRequest(string Name, bool IsActive);
