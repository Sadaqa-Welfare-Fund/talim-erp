using Microsoft.EntityFrameworkCore;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Infrastructure.Persistence;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Notifications.Infrastructure.Repositories;

public sealed class NotificationRepository(NotificationsDbContext dbContext)
    : EfRepository<NotificationsDbContext, Notification>(dbContext), INotificationRepository
{
    private readonly NotificationsDbContext _dbContext = dbContext;

    /// <inheritdoc />
    public Task<int> MarkAllReadAsync(
        string userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default) =>
        _dbContext.Notifications
            // The same predicate UnreadNotificationsByUserSpecification carries. Written out rather than
            // reusing the specification because ExecuteUpdate needs an IQueryable the evaluator does not
            // produce — which is exactly why the agreement between the two is asserted by a test.
            .Where(notification =>
                notification.Recipient.UserId == userId &&
                notification.Channel == NotificationChannel.InApp &&
                notification.Status != NotificationStatus.Cancelled &&
                notification.ReadAt == null)
            // Exactly the columns Notification.MarkAsRead writes, with the same value. This is a second
            // definition of "read"; drifting from the first is the failure mode the tests guard.
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(notification => notification.ReadAt, nowUtc)
                    .SetProperty(notification => notification.LastUpdatedUtc, nowUtc),
                cancellationToken);

    /// <inheritdoc />
    public Task<int> MarkReadAsync(
        Guid notificationId,
        string userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        _dbContext.Notifications
            // Id, ownership and "not already read" in one predicate. The ownership clause is the security
            // control: this statement has no way to address a row belonging to somebody else, so there is no
            // check to forget. The ReadAt clause is what makes a second call idempotent — it affects nothing
            // and leaves the original read time alone.
            //
            // Channel and status are deliberately absent. A notification the caller owns is theirs to mark
            // whatever its channel, and marking a failed one read is a reasonable thing for a user to do. The
            // inbox decides what to *show*; this decides what may be *touched*.
            .Where(notification =>
                notification.Id == notificationId &&
                notification.Recipient.UserId == userId &&
                notification.ReadAt == null)
            // The same two columns MarkAllReadAsync writes, and the same two Notification.MarkAsRead writes.
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(notification => notification.ReadAt, nowUtc)
                    .SetProperty(notification => notification.LastUpdatedUtc, nowUtc),
                cancellationToken);
}
