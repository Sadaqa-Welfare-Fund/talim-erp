namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One project type to create.</summary>
public sealed record CreateProjectTypeItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of project types. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreateProjectTypesRequest : List<CreateProjectTypeItem>;

public sealed record UpdateProjectTypeRequest(string Name, bool IsActive);
