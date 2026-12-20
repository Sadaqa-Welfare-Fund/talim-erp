namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/campaigns/{id}/tags</c> — the campaign's complete new tag set. An empty or absent
/// list clears it.</summary>
public sealed record SetCampaignTagsRequest(IReadOnlyList<Guid>? TagIds);
