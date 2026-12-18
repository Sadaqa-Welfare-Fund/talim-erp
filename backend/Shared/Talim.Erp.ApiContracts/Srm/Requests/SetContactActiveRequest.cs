namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Body for <c>POST /api/contacts/{id}/active</c> — the target activeness. Mirrors the Supplier
/// set-active shape.</summary>
public sealed record SetContactActiveRequest(bool IsActive);
