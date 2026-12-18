namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One country to create — its name and a 3-letter code (composes the project code).</summary>
public sealed record CreateCountryItem(string Name, string Code);

/// <summary>Bulk create payload — a top-level JSON array. Existing names and in-payload duplicates are skipped;
/// a code that collides with a different country is rejected.</summary>
public sealed class CreateCountriesRequest : List<CreateCountryItem>;

public sealed record UpdateCountryRequest(string Name, string Code, bool IsActive);
