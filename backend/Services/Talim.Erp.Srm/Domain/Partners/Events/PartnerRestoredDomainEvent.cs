using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerRestoredDomainEvent : DomainEventBase
{
    public PartnerRestoredDomainEvent(Guid partnerId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
    }

    public Guid PartnerId { get; }
}
