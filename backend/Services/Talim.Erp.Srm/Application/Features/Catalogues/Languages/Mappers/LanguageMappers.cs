using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Mappers;

internal static class LanguageMappers
{
    public static LanguageDto ToDto(Language language) => new(
        language.Id,
        language.Name,
        language.IsActive,
        language.CreatedOnUtc,
        language.CreatedBy,
        language.LastModifiedOnUtc,
        language.LastModifiedBy);

    public static LanguageResponse ToResponse(LanguageDto dto) => new(
        dto.Id,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
