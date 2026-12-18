using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

public sealed class ProjectPausedDomainEvent : DomainEventBase
{
    public ProjectPausedDomainEvent(Guid projectId, DateTimeOffset occurredOnUtc, Guid? pausedByUserId, string? reason)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
        PausedByUserId = pausedByUserId;
        Reason = reason;
    }

    public Guid ProjectId { get; }

    public Guid? PausedByUserId { get; }
    public string? Reason { get; }
}
