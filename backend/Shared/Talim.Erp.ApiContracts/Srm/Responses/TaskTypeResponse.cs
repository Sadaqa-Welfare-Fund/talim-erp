namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a task type catalogue record.</summary>
public sealed record TaskTypeResponse(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
