namespace Talim.Erp.Srm.Application.DTOs;

public sealed record PartnerAssessmentScoreDto(
    Guid PartnerId,
    decimal? OverallScore,
    int RatedCriterionCount,
    IReadOnlyList<PartnerAssessmentCriterionScoreDto> Criteria);

public sealed record PartnerAssessmentCriterionScoreDto(
    CatalogueRefDto Criterion,
    bool IsRatable,
    decimal? AverageScore,
    int RatingCount);
