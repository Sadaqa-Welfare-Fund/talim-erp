namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a country catalogue record.</summary>
public sealed record CountryResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
