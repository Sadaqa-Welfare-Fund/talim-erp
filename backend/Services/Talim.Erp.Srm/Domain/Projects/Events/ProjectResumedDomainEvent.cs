using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectResumedDomainEvent : DomainEventBase
{
    public ProjectResumedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
    }

    public Guid ProjectId { get; }
}
