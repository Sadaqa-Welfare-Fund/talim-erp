namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/projects/{id}/tags</c> — the project's complete new tag set. An empty or absent
/// list clears it.</summary>
public sealed record SetProjectTagsRequest(IReadOnlyList<Guid>? TagIds);
