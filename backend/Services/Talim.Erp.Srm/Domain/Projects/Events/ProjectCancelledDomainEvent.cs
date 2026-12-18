using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectCancelledDomainEvent : DomainEventBase
{
    public ProjectCancelledDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc, Guid? cancelledByUserId, string? reason)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
        CancelledByUserId = cancelledByUserId;
        Reason = reason;
    }

    public Guid ProjectId { get; }

    public Guid? CancelledByUserId { get; }
    public string? Reason { get; }
}
