using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Notifications.Application.Contracts.Persistence;

public interface INotificationRepository : IRepository<Notification>, IReadRepository<Notification>
{
    /// <summary>
    /// Marks every one of a user's unread in-app notifications read, in one statement.
    ///
    /// <para>
    /// A set-based update rather than a load-then-save loop, and the difference is not micro-optimisation: the
    /// reference implementation loops with one update per row, so a user with a few hundred unread
    /// notifications pays for every one of them. It also sidesteps the optimistic concurrency token entirely —
    /// <c>LastUpdatedUtc</c> is written by every delivery attempt, so a loop over a few hundred rows is a few
    /// hundred chances to collide with the dispatcher.
    /// </para>
    ///
    /// <para>
    /// The trade is that this path knows what "read" means without going through
    /// <see cref="Notification.MarkAsRead"/> — a second definition of the same thing. It must therefore write
    /// exactly the columns that method writes, and a test asserts the two agree rather than leaving it to
    /// whoever edits one of them next.
    /// </para>
    /// </summary>
    /// <param name="userId">The caller's local user id, as stored on the recipient.</param>
    /// <param name="nowUtc">The read time to stamp.</param>
    /// <returns>How many notifications were marked.</returns>
    Task<int> MarkAllReadAsync(string userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks one notification read, but only if it belongs to the caller and is not already read.
    ///
    /// <para>
    /// A conditional statement rather than a load-then-save, because the load-then-save cannot work here.
    /// <c>LastUpdatedUtc</c> is the record's concurrency token and the dispatcher writes it on every delivery
    /// attempt, so a user clicking a notification a second after it arrives contends with the dispatcher's own
    /// write. Catching that in a handler is impossible: <c>EfRepository.SaveChangesAsync</c> is a no-op, so the
    /// <c>DbUpdateConcurrencyException</c> is raised by <c>TransactionBehavior</c> after the handler has
    /// already returned.
    /// </para>
    ///
    /// <para>
    /// So the race is removed instead of handled. Ownership lives in the predicate rather than in a comparison
    /// after a load — a statement that cannot address another user's row cannot update one — and idempotence is
    /// the <c>ReadAt is null</c> clause, which leaves an already-read notification's original read time alone.
    /// </para>
    /// </summary>
    /// <returns>
    /// 1 when the notification was marked. <b>0 is ambiguous on purpose</b>: no such notification, not the
    /// caller's, or already read. The caller reads the row once — only in that case — to tell them apart.
    /// </returns>
    Task<int> MarkReadAsync(
        Guid notificationId, string userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
}
