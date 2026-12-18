using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.DTOs;
using Talim.Erp.Notifications.Application.Mappers;
using Talim.Erp.Notifications.Domain.Specifications;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Queries.GetUserNotifications;

public sealed class GetUserNotificationsQueryHandler(
    INotificationRepository notificationRepository,
    ICurrentUserContext currentUser)
    : IRequestHandler<GetUserNotificationsQuery, Result<NotificationInboxDto>>
{
    private readonly INotificationRepository _notificationRepository = notificationRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public async ValueTask<Result<NotificationInboxDto>> Handle(
        GetUserNotificationsQuery request, CancellationToken cancellationToken)
    {
        // No local user yet — an authenticated caller whose IdP subject the mirror has not seen. That is a
        // provisioning state, not a fault: an error here would make a new user's first login look broken, and
        // an empty inbox is the truth about how many notifications they have been sent.
        if (_currentUser.LocalUserId is not { } localUserId)
        {
            return Result.Success(Empty(request));
        }

        // The recipient is stored as a string; the caller is a Guid. The dispatcher bridges the same two the
        // same way (Guid.TryParse over Recipient.UserId), and a userless notification carries an empty
        // recipient id, so it matches no caller.
        var userId = localUserId.ToString();

        var page = new NotificationsByUserSpecification(
            userId, request.PageNumber, request.PageSize, request.UnreadOnly);

        var notifications = await _notificationRepository.ListAsync(page, cancellationToken);

        // Ardalis evaluates CountAsync criteria-only, so the total describes the whole inbox rather than the
        // page window — the same reason the SRM list handlers reuse one specification for both.
        var totalCount = await _notificationRepository.CountAsync(page, cancellationToken);

        // A second, criteria-only specification rather than a count over the page: the badge describes the
        // inbox, and it must not change when the user turns a page. Its recipient/channel/cancelled rules are
        // identical to the page's, and a test asserts the two select the same rows.
        var unreadCount = await _notificationRepository.CountAsync(
            new UnreadNotificationsByUserSpecification(userId), cancellationToken);

        IReadOnlyCollection<NotificationDto> items = [.. notifications.Select(NotificationMapper.ToDto)];

        return Result.Success(
            new NotificationInboxDto(
                new PaginationResult<NotificationDto>(items, totalCount, request.PageNumber, request.PageSize),
                unreadCount));
    }

    private static NotificationInboxDto Empty(GetUserNotificationsQuery request) =>
        new(new PaginationResult<NotificationDto>([], 0, request.PageNumber, request.PageSize), 0);
}
