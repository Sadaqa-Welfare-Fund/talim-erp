using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Mappers;

internal static class RedFlagMappers
{
    public static RedFlagDto ToDto(RedFlag redFlag) => new(
        redFlag.Id,
        redFlag.Name,
        redFlag.IsActive,
        redFlag.CreatedOnUtc,
        redFlag.CreatedBy,
        redFlag.LastModifiedOnUtc,
        redFlag.LastModifiedBy);

    public static RedFlagResponse ToResponse(RedFlagDto dto) => new(
        dto.Id,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
