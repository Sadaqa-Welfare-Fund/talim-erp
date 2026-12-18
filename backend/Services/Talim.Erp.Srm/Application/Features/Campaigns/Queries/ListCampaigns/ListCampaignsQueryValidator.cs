using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;

public sealed class ListCampaignsQueryValidator : AbstractValidator<ListCampaignsQuery>
{
    public ListCampaignsQueryValidator()
    {
        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
        RuleFor(q => q.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);

        // Guard the paging offset against 32-bit overflow: the spec computes Skip((PageNumber-1)*PageSize) in
        // int, so a large enough PageNumber would wrap negative and fail at query time (500). Reject up front
        // (400). Computed in long so the check itself cannot overflow.
        RuleFor(q => q)
            .Must(q => (long)(q.PageNumber - 1) * q.PageSize <= int.MaxValue)
            .WithName(nameof(ListCampaignsQuery.PageNumber))
            .WithMessage("The requested page range is too large.");
    }
}
