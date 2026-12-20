using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Campaigns.Events;

public sealed class CampaignCreatedDomainEvent : DomainEventBase
{
    public CampaignCreatedDomainEvent(Guid campaignId, string name, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        CampaignId = campaignId;
        Name = name;
    }

    public Guid CampaignId { get; }
    public string Name { get; }
}
