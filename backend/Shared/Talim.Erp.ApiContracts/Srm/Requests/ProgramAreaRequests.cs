namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One program area to create.</summary>
public sealed record CreateProgramAreaItem(string Name, string? Description);

/// <summary>Bulk create payload — a top-level JSON array of program areas. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreateProgramAreasRequest : List<CreateProgramAreaItem>;

public sealed record UpdateProgramAreaRequest(string Name, string? Description, bool IsActive);
