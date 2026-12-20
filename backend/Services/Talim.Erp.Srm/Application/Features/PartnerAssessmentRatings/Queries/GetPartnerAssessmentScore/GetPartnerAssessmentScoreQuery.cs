using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.GetPartnerAssessmentScore;

/// <summary>The score describes a partner whole, so it takes no filter beyond the partner it addresses — and
/// no validator, because there is no input to rule on.</summary>
public sealed record GetPartnerAssessmentScoreQuery(Guid PartnerId)
    : IRequest<Result<PartnerAssessmentScoreDto>>;
