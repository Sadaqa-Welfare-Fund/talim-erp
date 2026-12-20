using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerActivatedDomainEvent : DomainEventBase
{
    public PartnerActivatedDomainEvent(Guid partnerId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
    }

    public Guid PartnerId { get; }
}
