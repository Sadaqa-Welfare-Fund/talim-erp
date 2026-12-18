namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Sets the approval-for-new-projects gate. `approved=false` revokes. `reason` is optional.</summary>
public sealed record SetPartnerApprovalRequest(bool Approved, string? Reason = null);
