using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Campaigns.Events;

/// <summary>
/// A campaign's manager was set or changed to a real user. Raised by <c>Campaign.SetManager</c> only for a
/// genuine non-empty assignment — clearing the manager, keeping the same one, or an empty Guid raise
/// nothing. Carries what its handlers describe from, never loading the aggregate back: the new manager for
/// the notification, the name so a handler can name the campaign, and the previous manager because the event
/// is the only place it survives (the activity log's prose carries no ids).
/// </summary>
public sealed class CampaignManagerAssignedDomainEvent : DomainEventBase
{
    public CampaignManagerAssignedDomainEvent(
        Guid campaignId,
        DateTimeOffset occurredOnUtc,
        Guid? previousManagerUserId,
        Guid newManagerUserId,
        string name)
        : base(occurredOnUtc)
    {
        CampaignId = campaignId;
        PreviousManagerUserId = previousManagerUserId;
        NewManagerUserId = newManagerUserId;
        Name = name;
    }

    public Guid CampaignId { get; }

    /// <summary>Who managed the campaign before, if anyone. No handler consumes it today; carried because
    /// adding it later would be a breaking event change.</summary>
    public Guid? PreviousManagerUserId { get; }

    /// <summary>Who manages the campaign now — the notification's recipient.</summary>
    public Guid NewManagerUserId { get; }

    /// <summary>The campaign's name, already trimmed. Carried so a handler can name the campaign rather than
    /// an identifier.</summary>
    public string Name { get; }
}
