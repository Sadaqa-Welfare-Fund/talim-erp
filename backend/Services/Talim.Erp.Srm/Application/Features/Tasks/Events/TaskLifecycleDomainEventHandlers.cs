using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.Features.Tasks.Events;

// Each transition (and creation) appends one activity-log row, atomic with the state change via
// TransactionBehavior — which is why nothing here calls SaveChangesAsync. For cancel and block the reason goes
// into the description; the actor does not. It is carried by the row's `actor` field, resolved on read from
// the audit stamp, and by the aggregate's own CancelledByUserId / BlockedByUserId — both of which name it
// rather than storing a bare id in prose the append-only log could never revise.
//
// The action label names the state reached, not the verb, so a reader scanning the log sees the task's history
// as a sequence of states.

public sealed class TaskCreatedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskCreatedDomainEvent>
{
    public async ValueTask Handle(TaskCreatedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(n.TaskId, "Created", "Task created.", n.OccurredOnUtc), ct);
}

public sealed class TaskReassignedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskReassignedDomainEvent>
{
    // Neither assignee appears in the description — the house rule above: a bare id in stored text is
    // unrenderable and unrepairable. The new assignee is readable from the task row itself; the actor comes
    // from the audit columns; the previous assignee lives only on the event, by design.
    public async ValueTask Handle(TaskReassignedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(n.TaskId, "Reassigned", "Task reassigned.", n.OccurredOnUtc), ct);
}

public sealed class TaskStartedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskStartedDomainEvent>
{
    public async ValueTask Handle(TaskStartedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(n.TaskId, "InProgress", "Task started (in progress).", n.OccurredOnUtc), ct);
}

public sealed class TaskCompletedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskCompletedDomainEvent>
{
    public async ValueTask Handle(TaskCompletedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(n.TaskId, "Completed", "Task completed.", n.OccurredOnUtc), ct);
}

public sealed class TaskCancelledDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskCancelledDomainEvent>
{
    // n.CancelledByUserId is deliberately not composed in. The description used to lead with it so that
    // truncation — Create cuts at 500 characters, a reason may run to 1000 — could not drop the attribution.
    // That reasoning ended when the actor became a field: `actor` does not truncate, and a bare id in stored
    // text is unrenderable and unrepairable, the log being append-only.
    public async ValueTask Handle(TaskCancelledDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(
            n.TaskId, "Cancelled", DescriptionComposer.Describe("Task cancelled", n.Reason), n.OccurredOnUtc), ct);
}

// Block axis — logged like any other action; Blocked carries its reason, and leaves its actor to the `actor`
// field and to TaskItem.BlockedByUserId, for the same reason Cancelled does.

public sealed class TaskBlockedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskBlockedDomainEvent>
{
    public async ValueTask Handle(TaskBlockedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(
            n.TaskId, "Blocked", DescriptionComposer.Describe("Task blocked", n.Reason), n.OccurredOnUtc), ct);
}

public sealed class TaskUnblockedDomainEventHandler(ITaskActivityLogRepository log)
    : INotificationHandler<TaskUnblockedDomainEvent>
{
    public async ValueTask Handle(TaskUnblockedDomainEvent n, CancellationToken ct) =>
        await log.AddAsync(TaskActivityLog.Create(n.TaskId, "Unblocked", "Task unblocked.", n.OccurredOnUtc), ct);
}

/// <summary>Composes the description for the two actions that carry a reason, keeping the shape in one place so
/// cancel and block cannot drift apart. It took an actor too, until the actor became a field of its own —
/// <c>*ActivityLogResponse.actor</c> — and a field does not need to be defended against truncation.</summary>
file static class DescriptionComposer
{
    public static string Describe(string action, string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? $"{action}." : $"{action}: {reason}";
}
