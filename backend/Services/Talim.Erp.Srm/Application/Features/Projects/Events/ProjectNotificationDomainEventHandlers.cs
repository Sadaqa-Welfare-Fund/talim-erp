using Mediator;
using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Domain.Projects.Events;

namespace Talim.Erp.Srm.Application.Features.Projects.Events;

// Asking Notifications to tell somebody, kept apart from the activity-log projections for the same reason the
// task handlers are: recording what happened and telling a person about it are different jobs. Publishing
// happens inside the transaction TransactionBehavior already opened, so both outbox envelopes commit with the
// project — a notification about a project that rolled back is unrepresentable.

/// <summary>
/// Tells the NEW manager a project is theirs — on creation with a manager and on a manager change alike (one
/// event covers both; it only exists when a real user was genuinely assigned). The previous manager is
/// deliberately not notified, and a user assigning themselves is notified like anyone else. Standard
/// InApp+Email pair: per-act correlation, in-app half is the inbox copy, email half rides
/// `srm.project-assigned` with the address resolved at queue time.
/// </summary>
public sealed class ProjectManagerAssignedNotificationDomainEventHandler(IIntegrationEventPublisher publisher)
    : INotificationHandler<ProjectManagerAssignedDomainEvent>
{
    private readonly IIntegrationEventPublisher _publisher = publisher;

    public async ValueTask Handle(ProjectManagerAssignedDomainEvent n, CancellationToken ct) =>
        await _publisher.PublishAllAsync(
            UserActionNotification.Build(
                sourceModule: "Srm",
                recipientUserId: n.NewManagerUserId,
                subject: "A project was assigned to you",
                body: $"You have been assigned as manager of the project \"{n.Title}\".",
                emailTemplateKey: "srm.project-assigned",
                metadata: new Dictionary<string, string>
                {
                    ["EntityType"] = "Project",
                    ["EntityId"] = n.ProjectId.ToString(),
                    ["Title"] = n.Title,
                    ["ActionUrl"] = $"/projects/{n.ProjectId}",
                }),
            ct);
}
