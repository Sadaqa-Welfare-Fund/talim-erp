using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

public sealed class TaskBlockedDomainEvent : DomainEventBase
{
    public TaskBlockedDomainEvent(
        Guid taskId, DateTimeOffset occurredOnUtc, Guid? blockedByUserId, string? reason)
        : base(occurredOnUtc)
    {
        TaskId = taskId;
        BlockedByUserId = blockedByUserId;
        Reason = reason;
    }

    public Guid TaskId { get; }

    public Guid? BlockedByUserId { get; }
    public string? Reason { get; }
}
