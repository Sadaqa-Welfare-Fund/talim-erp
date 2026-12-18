namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>Wire shape of a currency catalogue record; the natural key is the ISO 4217 <c>Code</c>.</summary>
public sealed record CurrencyResponse(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
