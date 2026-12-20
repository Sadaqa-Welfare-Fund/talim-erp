using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Notifications.Application.Contracts.Persistence;

public interface INotificationTemplateRepository : IRepository<NotificationTemplate>, IReadRepository<NotificationTemplate>
{
    Task<NotificationTemplate?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
}


