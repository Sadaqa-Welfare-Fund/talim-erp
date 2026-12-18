using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Mappers;

internal static class PartnerTypeMappers
{
    public static PartnerTypeDto ToDto(PartnerType partnerType) => new(
        partnerType.Id,
        partnerType.Name,
        partnerType.IsActive,
        partnerType.CreatedOnUtc,
        partnerType.CreatedBy,
        partnerType.LastModifiedOnUtc,
        partnerType.LastModifiedBy);

    public static PartnerTypeResponse ToResponse(PartnerTypeDto dto) => new(
        dto.Id,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
