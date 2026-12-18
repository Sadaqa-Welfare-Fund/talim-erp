namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a campaign type catalogue record.</summary>
public sealed record CampaignTypeResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
