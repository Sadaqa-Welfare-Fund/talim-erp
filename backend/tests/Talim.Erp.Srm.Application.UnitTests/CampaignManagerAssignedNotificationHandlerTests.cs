using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Application.Features.Campaigns.Events;
using Talim.Erp.Srm.Domain.Campaigns.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins what SRM asks for when a campaign gets a manager: the standard InApp+Email pair to the NEW manager —
/// nothing to a displaced one (the event never reaches this handler for keep/clear/empty, pinned at the
/// domain), and a self-assignment notifies like any other.
/// </summary>
public class CampaignManagerAssignedNotificationHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 8, 6, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IIntegrationEventPublisher> _publisher = new();
    private readonly List<NotificationRequestedIntegrationEvent> _published = [];

    public CampaignManagerAssignedNotificationHandlerTests() =>
        _publisher
            .Setup(p => p.PublishAsync(
                It.IsAny<NotificationRequestedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationRequestedIntegrationEvent, CancellationToken>((e, _) => _published.Add(e));

    private Task Handle(Guid campaignId, Guid? previousManager, Guid newManager, string name) =>
        new CampaignManagerAssignedNotificationDomainEventHandler(_publisher.Object)
            .Handle(
                new CampaignManagerAssignedDomainEvent(campaignId, Occurred, previousManager, newManager, name),
                CancellationToken.None)
            .AsTask();

    private NotificationRequestedIntegrationEvent InAppHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.InApp);

    private NotificationRequestedIntegrationEvent EmailHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.Email);

    [Fact]
    public async Task An_assignment_requests_the_pair_for_the_new_manager()
    {
        var campaignId = Guid.NewGuid();
        var manager = Guid.NewGuid();

        await Handle(campaignId, null, manager, "Winter Appeal");

        Assert.Equal(2, _published.Count);
        var inApp = InAppHalf();
        Assert.Equal("Srm", inApp.SourceModule);
        Assert.Equal(manager.ToString(), inApp.RecipientUserId);
        Assert.Equal("A campaign was assigned to you", inApp.Subject);
        Assert.Contains("Winter Appeal", inApp.Body, StringComparison.Ordinal);
        Assert.Null(inApp.TemplateKey);
        Assert.Equal("srm.campaign-assigned", EmailHalf().TemplateKey);
    }

    /// <summary>The displaced manager gets nothing — both halves address the new one, and the previous id on
    /// the event is never a recipient.</summary>
    [Fact]
    public async Task The_previous_manager_is_not_notified_on_either_channel()
    {
        var previous = Guid.NewGuid();
        var newManager = Guid.NewGuid();

        await Handle(Guid.NewGuid(), previous, newManager, "Anything");

        Assert.Equal(2, _published.Count);
        Assert.All(_published, e => Assert.Equal(newManager.ToString(), e.RecipientUserId));
        Assert.All(_published, e => Assert.NotEqual(previous.ToString(), e.RecipientUserId));
    }

    [Fact]
    public async Task Assigning_yourself_still_notifies_you()
    {
        var self = Guid.NewGuid();

        await Handle(Guid.NewGuid(), null, self, "My own campaign");

        Assert.Equal(2, _published.Count);
        Assert.All(_published, e => Assert.Equal(self.ToString(), e.RecipientUserId));
    }

    /// <summary>The pair shares one correlation minted for THIS act — never the campaign id — and carries the
    /// locating metadata the inbox and the email template both render.</summary>
    [Fact]
    public async Task The_pair_shares_a_minted_correlation_and_carries_the_locating_metadata()
    {
        var campaignId = Guid.NewGuid();

        await Handle(campaignId, null, Guid.NewGuid(), "Winter Appeal");

        Assert.Equal(InAppHalf().CorrelationId, EmailHalf().CorrelationId);
        Assert.NotEqual(campaignId.ToString(), InAppHalf().CorrelationId);
        Assert.All(_published, e =>
        {
            Assert.NotNull(e.Metadata);
            Assert.Equal("Campaign", e.Metadata["EntityType"]);
            Assert.Equal(campaignId.ToString(), e.Metadata["EntityId"]);
            Assert.Equal("Winter Appeal", e.Metadata["Title"]);
            Assert.Equal($"/campaigns/{campaignId}", e.Metadata["ActionUrl"]);
            Assert.Null(e.RecipientEmail);
            Assert.Null(e.RecipientPhoneNumber);
        });
    }
}
