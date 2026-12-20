using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Mappers;

internal static class DocumentTypeMappers
{
    public static DocumentTypeDto ToDto(DocumentType documentType) => new(
        documentType.Id,
        documentType.Name,
        documentType.Description,
        documentType.IsActive,
        documentType.CreatedOnUtc,
        documentType.CreatedBy,
        documentType.LastModifiedOnUtc,
        documentType.LastModifiedBy);

    public static DocumentTypeResponse ToResponse(DocumentTypeDto dto) => new(
        dto.Id,
        dto.Name,
        dto.Description,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
