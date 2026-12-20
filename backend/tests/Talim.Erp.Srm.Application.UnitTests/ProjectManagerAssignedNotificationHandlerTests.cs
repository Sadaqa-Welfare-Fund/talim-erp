using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Application.Features.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins what SRM asks for when a project gets a manager — same contract as the campaign handler, with the
/// project's template key and action URL.
/// </summary>
public class ProjectManagerAssignedNotificationHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 8, 6, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IIntegrationEventPublisher> _publisher = new();
    private readonly List<NotificationRequestedIntegrationEvent> _published = [];

    public ProjectManagerAssignedNotificationHandlerTests() =>
        _publisher
            .Setup(p => p.PublishAsync(
                It.IsAny<NotificationRequestedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationRequestedIntegrationEvent, CancellationToken>((e, _) => _published.Add(e));

    private Task Handle(Guid projectId, Guid? previousManager, Guid newManager, string title) =>
        new ProjectManagerAssignedNotificationDomainEventHandler(_publisher.Object)
            .Handle(
                new ProjectManagerAssignedDomainEvent(projectId, Occurred, previousManager, newManager, title),
                CancellationToken.None)
            .AsTask();

    private NotificationRequestedIntegrationEvent InAppHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.InApp);

    private NotificationRequestedIntegrationEvent EmailHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.Email);

    [Fact]
    public async Task An_assignment_requests_the_pair_for_the_new_manager()
    {
        var projectId = Guid.NewGuid();
        var manager = Guid.NewGuid();

        await Handle(projectId, null, manager, "Winter Shelter");

        Assert.Equal(2, _published.Count);
        var inApp = InAppHalf();
        Assert.Equal("Srm", inApp.SourceModule);
        Assert.Equal(manager.ToString(), inApp.RecipientUserId);
        Assert.Equal("A project was assigned to you", inApp.Subject);
        Assert.Contains("Winter Shelter", inApp.Body, StringComparison.Ordinal);
        Assert.Null(inApp.TemplateKey);
        Assert.Equal("srm.project-assigned", EmailHalf().TemplateKey);
    }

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

        await Handle(Guid.NewGuid(), null, self, "My own project");

        Assert.Equal(2, _published.Count);
        Assert.All(_published, e => Assert.Equal(self.ToString(), e.RecipientUserId));
    }

    [Fact]
    public async Task The_pair_shares_a_minted_correlation_and_carries_the_locating_metadata()
    {
        var projectId = Guid.NewGuid();

        await Handle(projectId, null, Guid.NewGuid(), "Winter Shelter");

        Assert.Equal(InAppHalf().CorrelationId, EmailHalf().CorrelationId);
        Assert.NotEqual(projectId.ToString(), InAppHalf().CorrelationId);
        Assert.All(_published, e =>
        {
            Assert.NotNull(e.Metadata);
            Assert.Equal("Project", e.Metadata["EntityType"]);
            Assert.Equal(projectId.ToString(), e.Metadata["EntityId"]);
            Assert.Equal("Winter Shelter", e.Metadata["Title"]);
            Assert.Equal($"/projects/{projectId}", e.Metadata["ActionUrl"]);
            Assert.Null(e.RecipientEmail);
            Assert.Null(e.RecipientPhoneNumber);
        });
    }
}
