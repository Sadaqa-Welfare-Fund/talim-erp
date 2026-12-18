namespace Talim.Erp.Srm.Application.DTOs;

public sealed record CityDto(
    Guid Id,
    Guid CountryId,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
