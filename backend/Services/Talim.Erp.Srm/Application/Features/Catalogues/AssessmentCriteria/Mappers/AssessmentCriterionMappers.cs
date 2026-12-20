using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Mappers;

internal static class AssessmentCriterionMappers
{
    public static AssessmentCriterionDto ToDto(AssessmentCriterion criterion) => new(
        criterion.Id,
        criterion.PartnerTypeId,
        criterion.Name,
        criterion.IsActive,
        criterion.CreatedOnUtc,
        criterion.CreatedBy,
        criterion.LastModifiedOnUtc,
        criterion.LastModifiedBy);

    public static AssessmentCriterionResponse ToResponse(AssessmentCriterionDto dto) => new(
        dto.Id,
        dto.PartnerTypeId,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
