using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Mappers;

internal static class TaskTypeMappers
{
    public static TaskTypeDto ToDto(TaskType taskType) => new(
        taskType.Id,
        taskType.Name,
        taskType.IsActive,
        taskType.CreatedOnUtc,
        taskType.CreatedBy,
        taskType.LastModifiedOnUtc,
        taskType.LastModifiedBy);

    public static TaskTypeResponse ToResponse(TaskTypeDto dto) => new(
        dto.Id,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
