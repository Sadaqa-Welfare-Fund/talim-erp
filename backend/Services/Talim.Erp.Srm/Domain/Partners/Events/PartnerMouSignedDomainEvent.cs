using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerMouSignedDomainEvent : DomainEventBase
{
    public PartnerMouSignedDomainEvent(Guid partnerId, Guid? signedByUserId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        SignedByUserId = signedByUserId;
    }

    public Guid PartnerId { get; }
    public Guid? SignedByUserId { get; }
}
