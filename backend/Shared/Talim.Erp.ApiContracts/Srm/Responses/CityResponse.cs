namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// Wire shape of a city catalogue record. Carries <see cref="CountryId"/> and deliberately not the country's
/// name: the administrative caller lists cities per country and is already holding the countries it renders
/// from, so denormalizing the name here would buy nothing (the criterion response records the same decision).
/// </summary>
public sealed record CityResponse(
    Guid Id,
    Guid CountryId,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
