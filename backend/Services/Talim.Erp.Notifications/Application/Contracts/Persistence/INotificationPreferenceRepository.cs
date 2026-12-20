using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Notifications.Application.Contracts.Persistence;

public interface INotificationPreferenceRepository : IRepository<NotificationPreference>, IReadRepository<NotificationPreference>
{
    /// <summary>
    /// Looks up a preference by local user UUID + channel.
    /// </summary>
    /// <param name="userId">Local user UUID (User.Id) — not the Keycloak external ID.</param>
    /// <param name="channel">Notification channel.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<NotificationPreference?> GetByUserAndChannelAsync(Guid userId, NotificationChannel channel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every preference a user has stored, all channels in one query. For the reader that needs the whole set;
    /// callers addressing a single known channel keep using <see cref="GetByUserAndChannelAsync"/>.
    /// </summary>
    /// <param name="userId">Local user UUID (User.Id) — not the Keycloak external ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<NotificationPreference>> ListByUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
