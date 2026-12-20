namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One partner type to create.</summary>
public sealed record CreatePartnerTypeItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of partner types. Existing names and in-payload
/// duplicates are skipped server-side.</summary>
public sealed class CreatePartnerTypesRequest : List<CreatePartnerTypeItem>;

public sealed record UpdatePartnerTypeRequest(string Name, bool IsActive);
