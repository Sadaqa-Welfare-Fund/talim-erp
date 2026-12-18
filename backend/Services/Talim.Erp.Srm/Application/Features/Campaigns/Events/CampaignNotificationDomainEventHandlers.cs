using Mediator;
using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Domain.Campaigns.Events;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Events;

// Asking Notifications to tell somebody, kept apart from the activity-log projections for the same reason the
// task handlers are: recording what happened and telling a person about it are different jobs. Publishing
// happens inside the transaction TransactionBehavior already opened, so both outbox envelopes commit with the
// campaign — a notification about a campaign that rolled back is unrepresentable.

/// <summary>
/// Tells the NEW manager a campaign is theirs — on creation with a manager and on a manager change alike (one
/// event covers both; it only exists when a real user was genuinely assigned). The previous manager is
/// deliberately not notified, and a user assigning themselves is notified like anyone else. Standard
/// InApp+Email pair: per-act correlation, in-app half is the inbox copy, email half rides
/// `srm.campaign-assigned` with the address resolved at queue time.
/// </summary>
public sealed class CampaignManagerAssignedNotificationDomainEventHandler(IIntegrationEventPublisher publisher)
    : INotificationHandler<CampaignManagerAssignedDomainEvent>
{
    private readonly IIntegrationEventPublisher _publisher = publisher;

    public async ValueTask Handle(CampaignManagerAssignedDomainEvent n, CancellationToken ct) =>
        await _publisher.PublishAllAsync(
            UserActionNotification.Build(
                sourceModule: "Srm",
                recipientUserId: n.NewManagerUserId,
                subject: "A campaign was assigned to you",
                body: $"You have been assigned as manager of the campaign \"{n.Name}\".",
                emailTemplateKey: "srm.campaign-assigned",
                metadata: new Dictionary<string, string>
                {
                    ["EntityType"] = "Campaign",
                    ["EntityId"] = n.CampaignId.ToString(),
                    ["Title"] = n.Name,
                    ["ActionUrl"] = $"/campaigns/{n.CampaignId}",
                }),
            ct);
}
