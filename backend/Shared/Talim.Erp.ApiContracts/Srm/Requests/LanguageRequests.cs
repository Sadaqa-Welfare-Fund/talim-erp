namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One language to create.</summary>
public sealed record CreateLanguageItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of languages. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreateLanguagesRequest : List<CreateLanguageItem>;

public sealed record UpdateLanguageRequest(string Name, bool IsActive);
