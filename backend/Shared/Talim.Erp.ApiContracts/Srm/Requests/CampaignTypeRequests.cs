namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One campaign type to create — its name and a 3-letter code (composes the project code).</summary>
public sealed record CreateCampaignTypeItem(string Name, string Code);

/// <summary>Bulk create payload — a top-level JSON array. Existing names and in-payload duplicates are skipped;
/// a code that collides with a different type is rejected.</summary>
public sealed class CreateCampaignTypesRequest : List<CreateCampaignTypeItem>;

public sealed record UpdateCampaignTypeRequest(string Name, string Code, bool IsActive);
