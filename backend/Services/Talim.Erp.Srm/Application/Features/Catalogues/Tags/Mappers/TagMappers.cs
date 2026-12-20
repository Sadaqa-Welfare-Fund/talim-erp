using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Mappers;

internal static class TagMappers
{
    public static TagDto ToDto(Tag tag) => new(
        tag.Id,
        tag.Name,
        tag.IsActive,
        tag.CreatedOnUtc,
        tag.CreatedBy,
        tag.LastModifiedOnUtc,
        tag.LastModifiedBy);

    public static TagResponse ToResponse(TagDto dto) => new(
        dto.Id,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
