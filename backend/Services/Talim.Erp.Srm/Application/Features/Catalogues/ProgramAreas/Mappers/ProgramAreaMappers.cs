using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Mappers;

internal static class ProgramAreaMappers
{
    public static ProgramAreaDto ToDto(ProgramArea programArea) => new(
        programArea.Id,
        programArea.Name,
        programArea.Description,
        programArea.IsActive,
        programArea.CreatedOnUtc,
        programArea.CreatedBy,
        programArea.LastModifiedOnUtc,
        programArea.LastModifiedBy);

    public static ProgramAreaResponse ToResponse(ProgramAreaDto dto) => new(
        dto.Id,
        dto.Name,
        dto.Description,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
