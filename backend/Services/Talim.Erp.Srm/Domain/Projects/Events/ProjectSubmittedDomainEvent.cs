using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectSubmittedDomainEvent : DomainEventBase
{
    public ProjectSubmittedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
    }

    public Guid ProjectId { get; }
}
