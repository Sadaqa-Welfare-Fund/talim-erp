namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A hit's readable ancestor. <c>name</c> is null when it could not be resolved; the link is kept.
/// </summary>
public sealed record SearchParentResponse(string EntityType, Guid EntityId, string? Name);
