using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

public sealed class TaskCompletedDomainEvent : DomainEventBase
{
    public TaskCompletedDomainEvent(Guid taskId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc) => TaskId = taskId;

    public Guid TaskId { get; }
}
