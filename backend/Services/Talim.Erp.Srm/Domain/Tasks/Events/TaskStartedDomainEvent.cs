using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

public sealed class TaskStartedDomainEvent : DomainEventBase
{
    public TaskStartedDomainEvent(Guid taskId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc) => TaskId = taskId;

    public Guid TaskId { get; }
}
