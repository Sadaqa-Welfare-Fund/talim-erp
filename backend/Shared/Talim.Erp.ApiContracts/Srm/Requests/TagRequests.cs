namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One tag to create.</summary>
public sealed record CreateTagItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of tags. Existing names and in-payload duplicates
/// are skipped server-side.</summary>
public sealed class CreateTagsRequest : List<CreateTagItem>;

public sealed record UpdateTagRequest(string Name, bool IsActive);
