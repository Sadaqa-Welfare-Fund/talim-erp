using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerCreatedDomainEvent : DomainEventBase
{
    public PartnerCreatedDomainEvent(Guid partnerId, string name, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        Name = name;
    }

    public Guid PartnerId { get; }
    public string Name { get; }
}
