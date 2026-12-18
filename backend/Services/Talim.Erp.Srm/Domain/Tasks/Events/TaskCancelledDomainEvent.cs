using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

public sealed class TaskCancelledDomainEvent : DomainEventBase
{
    public TaskCancelledDomainEvent(
        Guid taskId, DateTimeOffset occurredOnUtc, Guid? cancelledByUserId, string? reason)
        : base(occurredOnUtc)
    {
        TaskId = taskId;
        CancelledByUserId = cancelledByUserId;
        Reason = reason;
    }

    public Guid TaskId { get; }

    public Guid? CancelledByUserId { get; }
    public string? Reason { get; }
}
