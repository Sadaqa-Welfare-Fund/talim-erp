namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>Mirrors the wire shape: the criterion and the rater are named references, the partner is a bare id
/// because every route returning a rating already scoped it. See <c>PartnerAssessmentRatingResponse</c>.</summary>
public sealed record PartnerAssessmentRatingDto(
    Guid Id,
    Guid PartnerId,
    CatalogueRefDto Criterion,
    int Score,
    string? Comment,
    UserRefDto RatedBy,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
