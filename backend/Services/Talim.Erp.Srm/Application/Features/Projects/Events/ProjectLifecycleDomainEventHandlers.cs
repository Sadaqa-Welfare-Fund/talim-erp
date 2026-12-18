using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Events;

namespace Talim.Erp.Srm.Application.Features.Projects.Events;

// Each transition (and creation) appends one activity-log row, atomic with the state change via
// TransactionBehavior. For approve/reject/cancel the reason goes into the description; the actor does not. It
// is carried by the row's `actor` field, resolved on read from the audit stamp, and by the aggregate's own
// ApprovedByUserId / PausedByUserId — both of which name it rather than storing a bare id in prose the
// append-only log could never revise.

public sealed class ProjectCreatedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectCreatedDomainEvent>
{
    public async ValueTask Handle(ProjectCreatedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "Created", "Project created.", n.OccurredOnUtc), ct);
}

public sealed class ProjectManagerAssignedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectManagerAssignedDomainEvent>
{
    // Neither manager appears in the description — the house rule above; the new manager is readable from the
    // project row, the previous one lives only on the event, by design.
    public async ValueTask Handle(ProjectManagerAssignedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "ManagerAssigned", "Manager assigned.", n.OccurredOnUtc), ct);
}

public sealed class ProjectSubmittedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectSubmittedDomainEvent>
{
    public async ValueTask Handle(ProjectSubmittedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "Proposal", "Project submitted for approval.", n.OccurredOnUtc), ct);
}

public sealed class ProjectApprovedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectApprovedDomainEvent>
{
    // n.ApprovedByUserId is deliberately not composed in — the row's `actor` names the approver, and
    // Project.ApprovedByUserId keeps it on the aggregate.
    public async ValueTask Handle(ProjectApprovedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(
            n.ProjectId, "Planned", "Project approved.", n.OccurredOnUtc), ct);
}

public sealed class ProjectRejectedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectRejectedDomainEvent>
{
    // n.RejectedByUserId is deliberately not composed in. The description used to lead with it so that
    // truncation — Create cuts at 500 characters, a reason may run to 1000 — could not drop the attribution.
    // That reasoning ended when the actor became a field: `actor` does not truncate, and a bare id in stored
    // text is unrenderable and unrepairable, the log being append-only.
    public async ValueTask Handle(ProjectRejectedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(
            n.ProjectId,
            "Rejected",
            $"Project rejected: {n.Reason}",
            n.OccurredOnUtc), ct);
}

public sealed class ProjectStartedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectStartedDomainEvent>
{
    public async ValueTask Handle(ProjectStartedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "InProgress", "Project started (in progress).", n.OccurredOnUtc), ct);
}

public sealed class ProjectCompletedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectCompletedDomainEvent>
{
    public async ValueTask Handle(ProjectCompletedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "Completed", "Project completed.", n.OccurredOnUtc), ct);
}

public sealed class ProjectCancelledDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectCancelledDomainEvent>
{
    public async ValueTask Handle(ProjectCancelledDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "Cancelled",
            string.IsNullOrWhiteSpace(n.Reason) ? "Project cancelled." : $"Project cancelled: {n.Reason}", n.OccurredOnUtc), ct);
}

// Health axis — the pause/resume actions are logged like any other; Paused carries its reason.

public sealed class ProjectPausedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectPausedDomainEvent>
{
    public async ValueTask Handle(ProjectPausedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "Paused",
            string.IsNullOrWhiteSpace(n.Reason) ? "Project paused." : $"Project paused: {n.Reason}", n.OccurredOnUtc), ct);
}

public sealed class ProjectResumedDomainEventHandler(IProjectActivityLogRepository log)
    : INotificationHandler<ProjectResumedDomainEvent>
{
    public async ValueTask Handle(ProjectResumedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(ProjectActivityLog.Create(n.ProjectId, "Resumed", "Project resumed from pause.", n.OccurredOnUtc), ct);
}
