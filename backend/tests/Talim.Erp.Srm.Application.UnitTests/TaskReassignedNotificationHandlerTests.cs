using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Application.Features.Tasks.Events;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins what SRM asks for when a task moves to someone: the standard InApp+Email pair to the NEW assignee —
/// and, the product decisions worth a test each, nothing at all to the previous assignee, while a
/// self-reassignment still notifies.
/// </summary>
public class TaskReassignedNotificationHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 8, 6, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IIntegrationEventPublisher> _publisher = new();
    private readonly List<NotificationRequestedIntegrationEvent> _published = [];

    public TaskReassignedNotificationHandlerTests() =>
        _publisher
            .Setup(p => p.PublishAsync(
                It.IsAny<NotificationRequestedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationRequestedIntegrationEvent, CancellationToken>((e, _) => _published.Add(e));

    private Task Handle(Guid taskId, Guid previousAssignee, Guid newAssignee, string title) =>
        new TaskReassignedNotificationDomainEventHandler(_publisher.Object)
            .Handle(
                new TaskReassignedDomainEvent(taskId, Occurred, previousAssignee, newAssignee, title),
                CancellationToken.None)
            .AsTask();

    private NotificationRequestedIntegrationEvent InAppHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.InApp);

    private NotificationRequestedIntegrationEvent EmailHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.Email);

    [Fact]
    public async Task A_reassigned_task_requests_the_pair_for_its_new_assignee()
    {
        var taskId = Guid.NewGuid();
        var newAssignee = Guid.NewGuid();

        await Handle(taskId, Guid.NewGuid(), newAssignee, "Collect the countersigned MoU");

        Assert.Equal(2, _published.Count);
        var inApp = InAppHalf();
        Assert.Equal("Srm", inApp.SourceModule);
        Assert.Equal(newAssignee.ToString(), inApp.RecipientUserId);
        Assert.Equal("A task was reassigned to you", inApp.Subject);
        Assert.Contains("Collect the countersigned MoU", inApp.Body, StringComparison.Ordinal);
        Assert.Equal("srm.task-reassigned", EmailHalf().TemplateKey);
        Assert.Null(inApp.TemplateKey);
    }

    /// <summary>The previous assignee gets nothing on either channel — notifications here are forward-looking,
    /// mirroring the reference system, which never sends "taken away from you" anywhere. Exactly the pair is
    /// published, both halves to the new assignee. Pinned so reversing it is a deliberate product change.</summary>
    [Fact]
    public async Task The_previous_assignee_is_not_notified_on_either_channel()
    {
        var previousAssignee = Guid.NewGuid();
        var newAssignee = Guid.NewGuid();

        await Handle(Guid.NewGuid(), previousAssignee, newAssignee, "Anything");

        Assert.Equal(2, _published.Count);
        _publisher.Verify(
            p => p.PublishAsync(
                It.IsAny<NotificationRequestedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        Assert.All(_published, e => Assert.Equal(newAssignee.ToString(), e.RecipientUserId));
        Assert.All(_published, e => Assert.NotEqual(previousAssignee.ToString(), e.RecipientUserId));
    }

    /// <summary>Same decision as creation: a user who takes a task for themselves still gets the records. The
    /// event only exists when the assignee CHANGED, so "already mine, edited again" never reaches this
    /// handler at all.</summary>
    [Fact]
    public async Task Reassigning_a_task_to_yourself_still_notifies_you()
    {
        var self = Guid.NewGuid();

        await Handle(Guid.NewGuid(), Guid.NewGuid(), self, "Review my own notes");

        Assert.Equal(2, _published.Count);
        Assert.All(_published, e => Assert.Equal(self.ToString(), e.RecipientUserId));
    }

    /// <summary>The recipient is the raw local user id on BOTH halves — subject resolution belongs to the
    /// in-app channel, address resolution to the queue handler; earlier is the recorded bug (Keycloak
    /// subjects are GUID-shaped too).</summary>
    [Fact]
    public async Task The_recipient_is_the_local_user_id_untransformed_on_both_halves()
    {
        var newAssignee = Guid.NewGuid();

        await Handle(Guid.NewGuid(), Guid.NewGuid(), newAssignee, "Anything");

        Assert.All(_published, e =>
        {
            Assert.True(Guid.TryParse(e.RecipientUserId, out var parsed));
            Assert.Equal(newAssignee, parsed);
            Assert.Null(e.RecipientEmail);
            Assert.Null(e.RecipientPhoneNumber);
            Assert.Null(e.ScheduledSendUtc);
        });
    }

    /// <summary>The pair shares one correlation id minted for THIS act — creation and each reassignment of
    /// one task correlate separately; the task's identity travels in metadata, which is also what the email
    /// template renders.</summary>
    [Fact]
    public async Task The_pair_shares_a_minted_correlation_and_carries_the_locating_metadata()
    {
        var taskId = Guid.NewGuid();

        await Handle(taskId, Guid.NewGuid(), Guid.NewGuid(), "Collect the countersigned MoU");

        Assert.Equal(InAppHalf().CorrelationId, EmailHalf().CorrelationId);
        Assert.False(string.IsNullOrWhiteSpace(InAppHalf().CorrelationId));
        Assert.NotEqual(taskId.ToString(), InAppHalf().CorrelationId);
        Assert.All(_published, e =>
        {
            Assert.NotNull(e.Metadata);
            Assert.Equal("Task", e.Metadata["EntityType"]);
            Assert.Equal(taskId.ToString(), e.Metadata["EntityId"]);
            Assert.Equal("Collect the countersigned MoU", e.Metadata["Title"]);
            Assert.Equal($"/tasks/{taskId}", e.Metadata["ActionUrl"]);
            Assert.Equal("A task was reassigned to you", e.Metadata["Headline"]);
        });
    }
}
