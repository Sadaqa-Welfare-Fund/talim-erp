using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Mappers;

internal static class ProjectTypeMappers
{
    public static ProjectTypeDto ToDto(ProjectType projectType) => new(
        projectType.Id,
        projectType.Name,
        projectType.IsActive,
        projectType.CreatedOnUtc,
        projectType.CreatedBy,
        projectType.LastModifiedOnUtc,
        projectType.LastModifiedBy);

    public static ProjectTypeResponse ToResponse(ProjectTypeDto dto) => new(
        dto.Id,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
