using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.Specifications;
using Talim.Erp.Notifications.Infrastructure.Persistence;
using Talim.Erp.SharedKernel.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Notifications.Infrastructure.Repositories;

public sealed class NotificationPreferenceRepository(NotificationsDbContext dbContext)
    : EfRepository<NotificationsDbContext, NotificationPreference>(dbContext), INotificationPreferenceRepository
{
    private readonly NotificationsDbContext _dbContext = dbContext;

    public Task<NotificationPreference?> GetByUserAndChannelAsync(Guid userId, NotificationChannel channel, CancellationToken cancellationToken = default) =>
        _dbContext.NotificationPreferences.FirstOrDefaultAsync(pref => pref.UserId == userId && pref.Channel == channel, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationPreference>> ListByUserAsync(
        Guid userId, CancellationToken cancellationToken = default) =>
        await ListAsync(new NotificationPreferencesByUserSpecification(userId), cancellationToken);
}
