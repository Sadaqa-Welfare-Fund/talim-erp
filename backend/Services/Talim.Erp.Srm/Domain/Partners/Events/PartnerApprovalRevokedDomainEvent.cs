using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

public sealed class PartnerApprovalRevokedDomainEvent : DomainEventBase
{
    public PartnerApprovalRevokedDomainEvent(Guid partnerId, Guid? revokedByUserId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        RevokedByUserId = revokedByUserId;
    }

    public Guid PartnerId { get; }
    public Guid? RevokedByUserId { get; }
}
