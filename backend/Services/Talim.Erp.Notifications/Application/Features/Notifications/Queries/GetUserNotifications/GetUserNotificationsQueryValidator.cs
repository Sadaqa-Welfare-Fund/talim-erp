using FluentValidation;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Queries.GetUserNotifications;

public sealed class GetUserNotificationsQueryValidator : AbstractValidator<GetUserNotificationsQuery>
{
    public GetUserNotificationsQueryValidator()
    {
        RuleFor(q => q.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);

        // Guard the paging offset against 32-bit overflow. The specification computes
        // Skip((PageNumber-1)*PageSize) in int; a large enough PageNumber would wrap negative and fail at query
        // time as a 500. Reject the combination up front as a 400. Computed in long so the check itself cannot
        // overflow. Copied deliberately from the SRM paged queries — PagedQueryBoundsTests exists because five
        // paged reads once shipped with no bounds at all.
        RuleFor(q => q)
            .Must(q => (long)(q.PageNumber - 1) * q.PageSize <= int.MaxValue)
            .WithName(nameof(GetUserNotificationsQuery.PageNumber))
            .WithMessage("The requested page range is too large.");

        // Nothing about the recipient: the query carries no user, by design. An unauthenticated or unmirrored
        // caller is not a validation failure — the handler reads an empty inbox for them, because that is a
        // provisioning state rather than a fault.
    }
}
