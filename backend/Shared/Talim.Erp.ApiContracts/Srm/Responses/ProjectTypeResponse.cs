namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a project type catalogue record.</summary>
public sealed record ProjectTypeResponse(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
