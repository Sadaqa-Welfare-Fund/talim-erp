namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a tag catalogue record.</summary>
public sealed record TagResponse(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
