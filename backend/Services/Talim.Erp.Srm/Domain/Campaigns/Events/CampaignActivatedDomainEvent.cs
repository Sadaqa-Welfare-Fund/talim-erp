using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Campaigns.Events;

public sealed class CampaignActivatedDomainEvent : DomainEventBase
{
    public CampaignActivatedDomainEvent(Guid campaignId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        CampaignId = campaignId;
    }

    public Guid CampaignId { get; }
}
