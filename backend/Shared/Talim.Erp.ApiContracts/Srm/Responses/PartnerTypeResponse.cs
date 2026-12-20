namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a partner type catalogue record.</summary>
public sealed record PartnerTypeResponse(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
