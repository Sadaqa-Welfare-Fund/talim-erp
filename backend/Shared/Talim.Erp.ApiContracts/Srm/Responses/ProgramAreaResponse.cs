namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a program area catalogue record.</summary>
public sealed record ProgramAreaResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
