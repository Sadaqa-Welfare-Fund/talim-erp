using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Mappers;

internal static class CampaignTypeMappers
{
    public static CampaignTypeDto ToDto(CampaignType t) => new(
        t.Id, t.Name, t.Code, t.IsActive,
        t.CreatedOnUtc, t.CreatedBy, t.LastModifiedOnUtc, t.LastModifiedBy);

    public static CampaignTypeResponse ToResponse(CampaignTypeDto dto) => new(
        dto.Id, dto.Name, dto.Code, dto.IsActive,
        dto.CreatedOnUtc, dto.CreatedBy, dto.LastModifiedOnUtc, dto.LastModifiedBy);
}
