using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.Features.Tasks.Events;

/// <summary>
/// An edit appends one row, committed atomically with the write. The description names the fields that moved
/// and carries no values. The status can never appear among them: it moves only through the guarded
/// transitions, which have rows of their own.
/// </summary>
public sealed class TaskUpdatedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskUpdatedDomainEvent>
{
    public async ValueTask Handle(TaskUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            TaskActivityLog.Create(
                notification.TaskId,
                "Updated",
                UpdateActivityDescription.Compose("Task updated", notification.ChangedFields),
                notification.OccurredOnUtc),
            cancellationToken);
}
