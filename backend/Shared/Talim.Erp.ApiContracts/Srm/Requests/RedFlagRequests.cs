namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One red flag to create.</summary>
public sealed record CreateRedFlagItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of red flags. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreateRedFlagsRequest : List<CreateRedFlagItem>;

public sealed record UpdateRedFlagRequest(string Name, bool IsActive);
