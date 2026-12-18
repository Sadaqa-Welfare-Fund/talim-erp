using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Events;

namespace Talim.Erp.Srm.Application.Features.Projects.Events;

/// <summary>
/// An edit appends one row, committed atomically with the write. The description names the fields that moved
/// and carries no values.
/// </summary>
public sealed class ProjectUpdatedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectUpdatedDomainEvent>
{
    public async ValueTask Handle(ProjectUpdatedDomainEvent notification, CancellationToken cancellationToken) =>
        await log.AddAsync(
            ProjectActivityLog.Create(
                notification.ProjectId,
                "Updated",
                UpdateActivityDescription.Compose("Project updated", notification.ChangedFields),
                notification.OccurredOnUtc),
            cancellationToken);
}
