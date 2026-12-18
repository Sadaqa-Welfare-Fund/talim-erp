using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaignActivity;

public sealed class ListCampaignActivityQueryValidator : AbstractValidator<ListCampaignActivityQuery>
{
    public ListCampaignActivityQueryValidator()
    {
        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);

        // Guard the paging offset against 32-bit overflow. The spec computes Skip((PageNumber-1)*PageSize)
        // in int; a large enough PageNumber would wrap negative and fail at query time (500). Reject the
        // combination up front (400). Computed in long so the check itself can't overflow.
        RuleFor(q => q)
            .Must(q => (long)(q.PageNumber - 1) * q.PageSize <= int.MaxValue)
            .WithName(nameof(ListCampaignActivityQuery.PageNumber))
            .WithMessage("The requested page range is too large.");
    }
}
