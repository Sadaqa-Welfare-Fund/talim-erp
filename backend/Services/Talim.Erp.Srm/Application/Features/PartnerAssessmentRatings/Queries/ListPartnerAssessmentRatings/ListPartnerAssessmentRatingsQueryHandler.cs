using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Specifications;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.ListPartnerAssessmentRatings;

public sealed class ListPartnerAssessmentRatingsQueryHandler(
    IPartnerAssessmentRatingRepository repository,
    IPartnerRepository partners,
    IPartnerAssessmentRatingReferenceNameResolver names)
    : IRequestHandler<ListPartnerAssessmentRatingsQuery, Result<PaginationResult<PartnerAssessmentRatingDto>>>
{
    public async ValueTask<Result<PaginationResult<PartnerAssessmentRatingDto>>> Handle(
        ListPartnerAssessmentRatingsQuery request, CancellationToken ct)
    {
        // Checked so that an empty page means "this partner has no ratings" rather than "there is no such
        // partner". The two are indistinguishable to a caller otherwise, and the route addresses the partner.
        if (!await partners.ExistsAsync(request.PartnerId, ct))
        {
            return Result<PaginationResult<PartnerAssessmentRatingDto>>.NotFound();
        }

        // One specification, two evaluations: the page and the count. Ardalis evaluates criteria-only for the
        // count, so the total reflects the filter without the paging — and cannot describe a different query
        // than the rows.
        var spec = new PartnerAssessmentRatingsListSpecification(
            request.PartnerId, request.AssessmentCriterionId, request.PageNumber, request.PageSize);

        var ratings = await repository.ListAsync(spec, ct);
        var total = await repository.CountAsync(spec, ct);

        // One lookup per reference kind for the whole page, never one per row.
        var referenceNames = await names.ResolveForListAsync(ratings, ct);

        IReadOnlyCollection<PartnerAssessmentRatingDto> items =
            ratings.Select(r => PartnerAssessmentRatingMappers.ToDto(r, referenceNames)).ToList();

        return Result<PaginationResult<PartnerAssessmentRatingDto>>.Success(
            new PaginationResult<PartnerAssessmentRatingDto>(
                items, total, request.PageNumber, request.PageSize));
    }
}
