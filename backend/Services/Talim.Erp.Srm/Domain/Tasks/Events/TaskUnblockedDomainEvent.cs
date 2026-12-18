using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

public sealed class TaskUnblockedDomainEvent : DomainEventBase
{
    public TaskUnblockedDomainEvent(Guid taskId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc) => TaskId = taskId;

    public Guid TaskId { get; }
}
