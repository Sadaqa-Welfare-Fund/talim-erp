using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectCreatedDomainEvent : DomainEventBase
{
    public ProjectCreatedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
    }

    public Guid ProjectId { get; }
}
