using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Mappers;

internal static class CountryMappers
{
    public static CountryDto ToDto(Country t) => new(
        t.Id, t.Name, t.Code, t.IsActive,
        t.CreatedOnUtc, t.CreatedBy, t.LastModifiedOnUtc, t.LastModifiedBy);

    public static CountryResponse ToResponse(CountryDto dto) => new(
        dto.Id, dto.Name, dto.Code, dto.IsActive,
        dto.CreatedOnUtc, dto.CreatedBy, dto.LastModifiedOnUtc, dto.LastModifiedBy);
}
