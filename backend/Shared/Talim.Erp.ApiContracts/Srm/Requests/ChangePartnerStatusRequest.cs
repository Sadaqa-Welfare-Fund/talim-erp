namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>PUT /api/partners/{id}/status</c> — the target PartnerStatus name.</summary>
public sealed record ChangePartnerStatusRequest(string Status);
