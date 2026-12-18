using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

/// <summary>
/// A task's assignee changed through an edit. Raised by <c>TaskItem.Update</c> only when the assignee actually
/// moved — an edit that keeps the assignee raises nothing — and carries what its handlers describe from,
/// never loading the aggregate back: the new assignee and the title for the notification, and the previous
/// assignee because it is the one datum irrecoverable after commit (the activity log's prose carries no ids
/// and the row itself now stores the new value).
/// </summary>
public sealed class TaskReassignedDomainEvent : DomainEventBase
{
    public TaskReassignedDomainEvent(
        Guid taskId,
        DateTimeOffset occurredOnUtc,
        Guid previousAssigneeUserId,
        Guid newAssigneeUserId,
        string title)
        : base(occurredOnUtc)
    {
        TaskId = taskId;
        PreviousAssigneeUserId = previousAssigneeUserId;
        NewAssigneeUserId = newAssigneeUserId;
        Title = title;
    }

    public Guid TaskId { get; }

    /// <summary>Who the task pointed at before the edit. No handler consumes it today; carried because the
    /// event is the only place it survives, and adding it later would be a breaking event change.</summary>
    public Guid PreviousAssigneeUserId { get; }

    /// <summary>Who has the work now — the notification's recipient. Non-nullable, as on the aggregate.</summary>
    public Guid NewAssigneeUserId { get; }

    /// <summary>The task's title, already trimmed by the edit. Carried so a handler can name the task rather
    /// than an identifier.</summary>
    public string Title { get; }
}
