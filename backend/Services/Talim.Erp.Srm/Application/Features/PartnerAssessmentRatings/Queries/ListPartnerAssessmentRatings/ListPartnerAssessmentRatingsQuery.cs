using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.ListPartnerAssessmentRatings;

/// <summary>One partner's ratings, newest first, optionally narrowed to a single criterion. Paged because a
/// partner accumulates ratings without bound — the same reason notes, partners and tasks are paged and the
/// criteria catalogue is not.</summary>
public sealed record ListPartnerAssessmentRatingsQuery(
    Guid PartnerId,
    Guid? AssessmentCriterionId = null,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PaginationResult<PartnerAssessmentRatingDto>>>;
