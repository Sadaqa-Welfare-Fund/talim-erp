namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One task type to create.</summary>
public sealed record CreateTaskTypeItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of task types. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreateTaskTypesRequest : List<CreateTaskTypeItem>;

public sealed record UpdateTaskTypeRequest(string Name, bool IsActive);
