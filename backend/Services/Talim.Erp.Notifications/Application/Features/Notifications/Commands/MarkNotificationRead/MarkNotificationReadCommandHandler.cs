using Ardalis.Result;
using Mediator;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkNotificationRead;

/// <summary>
/// One conditional statement on the happy path, and a single read only when that statement changed nothing.
///
/// <para>
/// The update matches on id, ownership and not-already-read together, so a success needs no prior load: the
/// database decided all three atomically. Zero rows means one of three things and the statement cannot say
/// which, so that — and only that — costs a lookup.
/// </para>
/// </summary>
public sealed class MarkNotificationReadCommandHandler(
    INotificationRepository notificationRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<MarkNotificationReadCommand, Result>
{
    private readonly INotificationRepository _notificationRepository = notificationRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        // No local user: there is nothing this caller can own. NotFound rather than Forbidden — an
        // unprovisioned caller learns only that the notification is not theirs to read, which is true.
        if (_currentUser.LocalUserId is not { } localUserId)
        {
            return Result.NotFound();
        }

        var userId = localUserId.ToString();

        var marked = await _notificationRepository.MarkReadAsync(
            request.NotificationId, userId, _timeProvider.GetUtcNow(), cancellationToken);

        if (marked > 0)
        {
            return Result.Success();
        }

        // Zero rows. Three possibilities, and the client deserves different answers: the notification does not
        // exist, it is somebody else's, or it was already read. Only now is a read worth paying for.
        var notification = await _notificationRepository.GetByIdAsync(request.NotificationId, cancellationToken);

        if (notification is null)
        {
            return Result.NotFound();
        }

        // Ordinal: both sides are a Guid rendered by the same ToString(), so a case difference would mean one
        // of them did not come from where it should have.
        if (!string.Equals(notification.Recipient.UserId, userId, StringComparison.Ordinal))
        {
            return Result.Forbidden();
        }

        // Theirs, and already read. Idempotent success — the original read time stands, which is what the
        // update's `ReadAt is null` clause protected.
        return Result.Success();
    }
}
