using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;

public sealed class GetInteractionFeedQueryValidator : AbstractValidator<GetInteractionFeedQuery>
{
    public GetInteractionFeedQueryValidator()
    {
        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);

        // The merge's own ceiling. Every paged read in this module guards the offset against overflow; this one
        // additionally guards the WORK, because assembling page P at size S costs the top P*S rows from every
        // log. Checked in long so the multiplication cannot overflow before the comparison does its job — the
        // same reason the other paged validators compute their offset check in long.
        RuleFor(q => q)
            .Must(q => (long)q.PageNumber * q.PageSize <= GetInteractionFeedQuery.MaxDepth)
            .WithName(nameof(GetInteractionFeedQuery.PageNumber))
            .WithMessage(
                "The requested page is beyond the feed's maximum depth of "
                + $"{GetInteractionFeedQuery.MaxDepth} rows. Narrow the feed with a date range, an actor or an "
                + "entity type instead of paging further.");

        // A window whose end precedes its start matches nothing, and silently returning an empty page would
        // leave the caller to work out why. Only checked when both are present — either alone is a half-open
        // range and perfectly valid.
        RuleFor(q => q)
            .Must(q => q.From is not { } from || q.To is not { } to || from <= to)
            .WithName(nameof(GetInteractionFeedQuery.From))
            .WithMessage("The start of the range must not be after its end.");
    }
}
