using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectRejectedDomainEvent : DomainEventBase
{
    public ProjectRejectedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc, Guid? rejectedByUserId, string reason)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
        RejectedByUserId = rejectedByUserId;
        Reason = reason;
    }

    public Guid ProjectId { get; }

    public Guid? RejectedByUserId { get; }
    public string Reason { get; } = string.Empty;
}
