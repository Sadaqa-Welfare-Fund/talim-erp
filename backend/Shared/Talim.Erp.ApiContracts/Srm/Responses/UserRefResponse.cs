namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A user referenced from an SRM response — id and display name. The id is the value the writes
/// accept, so a client can take it from a read and send it straight back.</summary>
public sealed record UserRefResponse(Guid Id, string Name);
