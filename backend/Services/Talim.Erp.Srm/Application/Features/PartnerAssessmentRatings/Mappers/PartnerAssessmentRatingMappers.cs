using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;

internal static class PartnerAssessmentRatingMappers
{
    /// <summary>A catalogue reference: the id as a string — the shape every catalogue reference in the module
    /// uses — plus its resolved name.</summary>
    private static CatalogueRefDto CatalogueRef(Guid id, string name) => new(id.ToString(), name);

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);

    /// <summary>Projects a rating plus the names the handler resolved. The names arrive as an argument rather
    /// than being fetched here: a mapper that reaches for a repository stops being a projection.</summary>
    public static PartnerAssessmentRatingDto ToDto(
        PartnerAssessmentRating rating, PartnerAssessmentRatingReferenceNames names) => new(
        rating.Id,
        rating.PartnerId,
        CatalogueRef(rating.AssessmentCriterionId, names.NameFor(rating.AssessmentCriterionId)),
        rating.Score,
        rating.Comment,
        new UserRefDto(rating.RatedByUserId, names.NameFor(rating.RatedByUserId)),
        rating.CreatedOnUtc,
        rating.CreatedBy,
        rating.LastModifiedOnUtc,
        rating.LastModifiedBy);

    public static PartnerAssessmentRatingResponse ToResponse(PartnerAssessmentRatingDto dto) => new(
        dto.Id,
        dto.PartnerId,
        Item(dto.Criterion),
        dto.Score,
        dto.Comment,
        new UserRefResponse(dto.RatedBy.Id, dto.RatedBy.Name),
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);

    public static PartnerAssessmentScoreResponse ToResponse(PartnerAssessmentScoreDto dto) => new(
        dto.PartnerId,
        dto.OverallScore,
        dto.RatedCriterionCount,
        dto.Criteria
            .Select(c => new PartnerAssessmentCriterionScoreResponse(
                Item(c.Criterion), c.IsRatable, c.AverageScore, c.RatingCount))
            .ToList());
}
