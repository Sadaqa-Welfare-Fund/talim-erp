namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/partners/{id}/tags</c> — the partner's complete new tag set. An empty or absent
/// list clears it.</summary>
public sealed record SetPartnerTagsRequest(IReadOnlyList<Guid>? TagIds);
