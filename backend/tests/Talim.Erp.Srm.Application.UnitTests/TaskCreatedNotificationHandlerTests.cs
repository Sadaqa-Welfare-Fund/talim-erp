using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Application.Features.Tasks.Events;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The first producer this system has, now publishing the standard InApp+Email pair: one act, two events —
/// the in-app half is the inbox copy, the email half rides the SRM template and the queue-time address
/// resolution. These tests pin what SRM asks for, per half and as a pair.
/// </summary>
public class TaskCreatedNotificationHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 8, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IIntegrationEventPublisher> _publisher = new();
    private readonly List<NotificationRequestedIntegrationEvent> _published = [];

    public TaskCreatedNotificationHandlerTests() =>
        _publisher
            .Setup(p => p.PublishAsync(
                It.IsAny<NotificationRequestedIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationRequestedIntegrationEvent, CancellationToken>((e, _) => _published.Add(e));

    private Task Handle(Guid taskId, Guid assignee, string title) =>
        new TaskCreatedNotificationDomainEventHandler(_publisher.Object)
            .Handle(new TaskCreatedDomainEvent(taskId, Occurred, assignee, title), CancellationToken.None)
            .AsTask();

    private NotificationRequestedIntegrationEvent InAppHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.InApp);

    private NotificationRequestedIntegrationEvent EmailHalf() =>
        Assert.Single(_published, e => e.Channel == NotificationChannel.Email);

    /// <summary>One act, one PAIR. A third publish would be a duplicate; a single one would drop a channel.</summary>
    [Fact]
    public async Task A_created_task_requests_the_inapp_and_email_pair()
    {
        var taskId = Guid.NewGuid();
        var assignee = Guid.NewGuid();

        await Handle(taskId, assignee, "Collect the countersigned MoU");

        Assert.Equal(2, _published.Count);
        _publisher.Verify(
            p => p.PublishAsync(
                It.IsAny<NotificationRequestedIntegrationEvent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));

        var inApp = InAppHalf();
        Assert.Equal("Srm", inApp.SourceModule);
        Assert.Equal(assignee.ToString(), inApp.RecipientUserId);
        Assert.Contains("Collect the countersigned MoU", inApp.Body, StringComparison.Ordinal);
        Assert.Equal(inApp.Subject, EmailHalf().Subject);
        Assert.Equal(inApp.Body, EmailHalf().Body);
    }

    /// <summary>The correlation id means "this act": the pair shares one minted id, and a second act mints
    /// another. The task's identity travels in metadata EntityId, not here.</summary>
    [Fact]
    public async Task The_pair_shares_one_minted_correlation_and_two_acts_do_not()
    {
        await Handle(Guid.NewGuid(), Guid.NewGuid(), "Anything");
        var firstCorrelation = InAppHalf().CorrelationId;
        Assert.Equal(firstCorrelation, EmailHalf().CorrelationId);
        Assert.NotEqual(InAppHalf().EventId, EmailHalf().EventId);

        _published.Clear();
        await Handle(Guid.NewGuid(), Guid.NewGuid(), "Anything");

        Assert.NotEqual(firstCorrelation, InAppHalf().CorrelationId);
    }

    /// <summary>
    /// The recipient is the raw local user id on BOTH halves — not resolved to a Keycloak subject, not
    /// reformatted. <c>InAppNotificationChannel</c> does the subject resolution itself, and the email address
    /// is resolved by the queue handler; doing either earlier is the recorded bug.
    /// </summary>
    [Fact]
    public async Task The_recipient_is_the_local_user_id_untransformed_on_both_halves()
    {
        var assignee = Guid.NewGuid();

        await Handle(Guid.NewGuid(), assignee, "Anything");

        Assert.Equal(assignee.ToString(), InAppHalf().RecipientUserId);
        Assert.Equal(assignee.ToString(), EmailHalf().RecipientUserId);
    }

    /// <summary>
    /// Self-assignment still notifies, and that is a decision rather than an omission. Suppressing would need
    /// a rule about when already knowing means not being told, which is not obvious — a task you create for
    /// yourself and schedule for next month is arguably worth the reminder. Pinned by a test so reversing it
    /// is deliberate.
    /// </summary>
    [Fact]
    public async Task Creating_a_task_for_yourself_still_notifies_you()
    {
        var self = Guid.NewGuid();

        await Handle(Guid.NewGuid(), self, "Review my own notes");

        Assert.Equal(2, _published.Count);
        Assert.All(_published, e => Assert.Equal(self.ToString(), e.RecipientUserId));
    }

    /// <summary>The in-app half's stored text IS the inbox copy, so it carries no template; the email half
    /// rides `srm.task-assigned`. Neither carries an address — the queue handler resolves the email from the
    /// user id, skipping cleanly when there is none while the in-app twin still lands.</summary>
    [Fact]
    public async Task The_inapp_half_is_plain_and_the_email_half_is_templated_and_addressless()
    {
        await Handle(Guid.NewGuid(), Guid.NewGuid(), "Anything");

        Assert.Null(InAppHalf().TemplateKey);
        Assert.Equal("srm.task-assigned", EmailHalf().TemplateKey);
        Assert.All(_published, e =>
        {
            Assert.Null(e.RecipientEmail);
            Assert.Null(e.RecipientPhoneNumber);
            Assert.Null(e.ScheduledSendUtc);
        });
    }

    /// <summary>The metadata is what lets a client navigate to the task and what the email template renders
    /// (`Title`, `ActionUrl`, plus the builder-defaulted `Headline`/`Message`). Written at the act or not at
    /// all.</summary>
    [Fact]
    public async Task The_pair_carries_enough_metadata_to_locate_and_render_the_task()
    {
        var taskId = Guid.NewGuid();

        await Handle(taskId, Guid.NewGuid(), "Collect the countersigned MoU");

        Assert.All(_published, e =>
        {
            Assert.NotNull(e.Metadata);
            Assert.Equal("Task", e.Metadata["EntityType"]);
            Assert.Equal(taskId.ToString(), e.Metadata["EntityId"]);
            Assert.Equal("Collect the countersigned MoU", e.Metadata["Title"]);
            Assert.Equal($"/tasks/{taskId}", e.Metadata["ActionUrl"]);
            Assert.Equal("A task was assigned to you", e.Metadata["Headline"]);
        });
    }
}
