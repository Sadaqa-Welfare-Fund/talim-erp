using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerApprovedForNewProjectsDomainEvent : DomainEventBase
{
    public PartnerApprovedForNewProjectsDomainEvent(Guid partnerId, Guid? approvedByUserId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        ApprovedByUserId = approvedByUserId;
    }

    public Guid PartnerId { get; }
    public Guid? ApprovedByUserId { get; }
}
