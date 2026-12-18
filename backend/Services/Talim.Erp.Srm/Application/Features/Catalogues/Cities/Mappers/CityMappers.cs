using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;

internal static class CityMappers
{
    public static CityDto ToDto(City city) => new(
        city.Id,
        city.CountryId,
        city.Name,
        city.IsActive,
        city.CreatedOnUtc,
        city.CreatedBy,
        city.LastModifiedOnUtc,
        city.LastModifiedBy);

    public static CityResponse ToResponse(CityDto dto) => new(
        dto.Id,
        dto.CountryId,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
