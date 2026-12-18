using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerSuspendedDomainEvent : DomainEventBase
{
    public PartnerSuspendedDomainEvent(Guid partnerId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
    }

    public Guid PartnerId { get; }
}
