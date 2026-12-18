using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Queries.GetAssessmentCriterion;

/// <summary>By the criterion's own id — globally unique, so the partner type is not needed to resolve it.</summary>
public sealed record GetAssessmentCriterionQuery(Guid Id) : IRequest<Result<AssessmentCriterionDto>>;
