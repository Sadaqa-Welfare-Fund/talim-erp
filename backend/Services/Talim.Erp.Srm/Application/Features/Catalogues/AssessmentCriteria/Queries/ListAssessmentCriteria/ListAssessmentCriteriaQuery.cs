using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Queries.ListAssessmentCriteria;

/// <summary>Both filters optional. Unfiltered the list spans every partner type and includes retired rows —
/// the administrative caller groups by <c>PartnerTypeId</c> and needs the retired ones to restore them.</summary>
public sealed record ListAssessmentCriteriaQuery(Guid? PartnerTypeId = null, bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<AssessmentCriterionDto>>>;
