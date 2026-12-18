using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

/// <summary>
/// A task was created. Carries the assignee and the title alongside the id, the way
/// <see cref="TaskCancelledDomainEvent"/> carries its actor and reason: a handler of this event describes what
/// happened from the event, never by loading the aggregate back.
/// <para>
/// The two extra fields arrived with the first handler that needed them — the one asking Notifications to tell
/// the assignee. Until then this event carried only its id, which made it the exception among the module's
/// events rather than the pattern.
/// </para>
/// </summary>
public sealed class TaskCreatedDomainEvent : DomainEventBase
{
    public TaskCreatedDomainEvent(
        Guid taskId, DateTimeOffset occurredOnUtc, Guid assigneeUserId, string title)
        : base(occurredOnUtc)
    {
        TaskId = taskId;
        AssigneeUserId = assigneeUserId;
        Title = title;
    }

    public Guid TaskId { get; }

    /// <summary>The person the task is assigned to. Non-nullable, as it is on the aggregate — a task cannot
    /// exist unassigned, which is what makes this event's recipient never a question.</summary>
    public Guid AssigneeUserId { get; }

    /// <summary>The task's title, already trimmed by the factory. Carried so a handler can name the task
    /// rather than an identifier.</summary>
    public string Title { get; }
}
