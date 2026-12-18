using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Campaigns.Events;

/// <summary>
/// A campaign was edited through the full-replace update. Carries the names of the fields that moved and no
/// values; an empty list says detection could not see what moved — an owned value object such as the campaign's
/// period — rather than that nothing changed. See <c>UpdatedFields</c>.
/// </summary>
public sealed class CampaignUpdatedDomainEvent : DomainEventBase
{
    public CampaignUpdatedDomainEvent(
        Guid campaignId, IReadOnlyList<string> changedFields, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        CampaignId = campaignId;
        ChangedFields = changedFields;
    }

    public Guid CampaignId { get; }

    /// <summary>The property identifiers that changed. See the type remarks.</summary>
    public IReadOnlyList<string> ChangedFields { get; }
}
