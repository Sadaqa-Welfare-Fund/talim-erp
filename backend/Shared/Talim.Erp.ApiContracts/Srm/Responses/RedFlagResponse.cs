namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a red flag catalogue record.</summary>
public sealed record RedFlagResponse(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
