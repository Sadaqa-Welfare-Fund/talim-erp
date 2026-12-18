namespace Talim.Erp.Srm.Application.DTOs;

public sealed record AssessmentCriterionDto(
    Guid Id,
    Guid PartnerTypeId,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
