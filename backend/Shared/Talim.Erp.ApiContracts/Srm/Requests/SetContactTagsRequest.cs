namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/contacts/{id}/tags</c> — the contact's complete new tag set. An empty or absent
/// list clears it.</summary>
public sealed record SetContactTagsRequest(IReadOnlyList<Guid>? TagIds);
