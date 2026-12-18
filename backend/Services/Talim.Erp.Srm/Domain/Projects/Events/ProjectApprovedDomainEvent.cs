using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectApprovedDomainEvent : DomainEventBase
{
    public ProjectApprovedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc, Guid? approvedByUserId)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
        ApprovedByUserId = approvedByUserId;
    }

    public Guid ProjectId { get; }

    public Guid? ApprovedByUserId { get; }
}
