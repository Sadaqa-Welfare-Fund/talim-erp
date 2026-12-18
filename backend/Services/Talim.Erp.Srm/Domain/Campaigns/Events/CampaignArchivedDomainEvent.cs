using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Campaigns.Events;

public sealed class CampaignArchivedDomainEvent : DomainEventBase
{
    public CampaignArchivedDomainEvent(Guid campaignId, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        CampaignId = campaignId;
    }

    public Guid CampaignId { get; }
}
