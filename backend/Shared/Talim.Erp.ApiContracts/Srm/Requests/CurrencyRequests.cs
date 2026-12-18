namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One currency to create — the ISO 4217 code and its display name.</summary>
public sealed record CreateCurrencyItem(string Code, string Name);

/// <summary>Bulk create payload — a top-level JSON array of currencies. Existing codes and in-payload duplicate
/// codes are skipped server-side.</summary>
public sealed class CreateCurrenciesRequest : List<CreateCurrencyItem>;

public sealed record UpdateCurrencyRequest(string Code, string Name, bool IsActive);
