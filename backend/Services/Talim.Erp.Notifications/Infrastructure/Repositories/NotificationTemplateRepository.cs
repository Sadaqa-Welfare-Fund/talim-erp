using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Infrastructure.Persistence;
using Talim.Erp.SharedKernel.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Notifications.Infrastructure.Repositories;

public sealed class NotificationTemplateRepository(NotificationsDbContext dbContext)
    : EfRepository<NotificationsDbContext, NotificationTemplate>(dbContext), INotificationTemplateRepository
{
    private readonly NotificationsDbContext _dbContext = dbContext;

    public Task<NotificationTemplate?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        _dbContext.NotificationTemplates.FirstOrDefaultAsync(template => template.Key == key, cancellationToken);
}


