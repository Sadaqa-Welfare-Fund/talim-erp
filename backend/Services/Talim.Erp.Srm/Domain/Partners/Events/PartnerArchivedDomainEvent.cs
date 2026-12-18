using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerArchivedDomainEvent : DomainEventBase
{
    public PartnerArchivedDomainEvent(Guid partnerId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
    }

    public Guid PartnerId { get; }
}
