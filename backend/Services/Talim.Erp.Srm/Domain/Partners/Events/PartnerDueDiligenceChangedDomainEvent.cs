using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerDueDiligenceChangedDomainEvent : DomainEventBase
{
    public PartnerDueDiligenceChangedDomainEvent(Guid partnerId, string status, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        Status = status;
    }

    public Guid PartnerId { get; }
    public string Status { get; }
}
