using Ardalis.Result;
using Mediator;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkAllNotificationsRead;

public sealed class MarkAllNotificationsReadCommandHandler(
    INotificationRepository notificationRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<MarkAllNotificationsReadCommand, Result>
{
    private readonly INotificationRepository _notificationRepository = notificationRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result> Handle(
        MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        // No local user, nothing owned, nothing to mark. Success rather than an error: "clear my inbox" on an
        // empty inbox has succeeded, and an unprovisioned caller's inbox is empty.
        if (_currentUser.LocalUserId is not { } localUserId)
        {
            return Result.Success();
        }

        await _notificationRepository.MarkAllReadAsync(
            localUserId.ToString(), _timeProvider.GetUtcNow(), cancellationToken);

        // The count is not returned. A client that just cleared its inbox re-reads it, and reporting how many
        // rows a statement touched invites a caller to treat zero as a failure — which it is not.
        return Result.Success();
    }
}
