using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.ListPartnerAssessmentRatings;

public sealed class ListPartnerAssessmentRatingsQueryValidator
    : AbstractValidator<ListPartnerAssessmentRatingsQuery>
{
    public ListPartnerAssessmentRatingsQueryValidator()
    {
        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);

        // Guard the paging offset against 32-bit overflow. The spec computes Skip((PageNumber-1)*PageSize) in
        // int; a large enough PageNumber would wrap negative and fail at query time (500). Reject the
        // combination up front (400). Computed in long so the check itself cannot overflow.
        RuleFor(q => q)
            .Must(q => (long)(q.PageNumber - 1) * q.PageSize <= int.MaxValue)
            .WithName(nameof(ListPartnerAssessmentRatingsQuery.PageNumber))
            .WithMessage("The requested page range is too large.");

        // Deliberately nothing on PartnerId or AssessmentCriterionId. The partner is checked in the handler,
        // where a missing one is a 404 rather than a validation error; a criterion filter naming something that
        // does not exist is an empty page, not an error — and the paged-query arch test constructs every query
        // with default ids, so a NotEmpty rule here would fail it.
    }
}
