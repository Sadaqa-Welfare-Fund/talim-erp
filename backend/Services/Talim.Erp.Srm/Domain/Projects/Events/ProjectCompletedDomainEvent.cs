using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectCompletedDomainEvent : DomainEventBase
{
    public ProjectCompletedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
    }

    public Guid ProjectId { get; }
}
