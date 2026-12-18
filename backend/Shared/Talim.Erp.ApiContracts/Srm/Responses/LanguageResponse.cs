namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a language catalogue record.</summary>
public sealed record LanguageResponse(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
