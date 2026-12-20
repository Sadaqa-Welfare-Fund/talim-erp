using Mediator;
using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.Features.Tasks.Events;

// Asking Notifications to tell somebody, kept in its own file rather than beside the activity-log projections
// in TaskLifecycleDomainEventHandlers. Recording what happened and telling a person about it are different
// jobs: the log is the module's own permanent record and must never be lost, while a notification is a message
// to someone else that a later change may decide to batch, suppress or route differently. Separate files let
// them be read, tested and changed apart.
//
// SRM never writes to the Notifications store. It cannot: TransactionBehavior throws when a command or a
// domain-event handler leaves a second module's DbContext dirty. The integration events are the only route,
// and publishing from here — inside the transaction the behavior already opened — is what enrols both outbox
// envelopes in the same commit as the task. A notification about a task that rolled back is therefore not
// something to guard against; it is unrepresentable.
//
// Each act publishes the standard InApp+Email PAIR via UserActionNotification.Build: the in-app half is the
// inbox copy (no template — the inbox reads the stored text and filters by channel, so the email row never
// appears there), and the email half carries an SRM template key and NO address — the Notifications module
// resolves it from the user id at queue time, skipping the email cleanly when the user has none while the
// in-app twin still lands. The pair shares one correlation id MINTED PER ACT: it means "this act", never
// "this task" — the task's identity travels in metadata EntityId — which is what a future delivery
// idempotency key can safely be built on.

/// <summary>
/// Tells a task's assignee that it exists. Creation and reassignment are the only task events that notify —
/// they are the two whose recipient is never a question. The transitions do not, deliberately, until there is
/// a decision about who each of them concerns.
/// </summary>
public sealed class TaskCreatedNotificationDomainEventHandler(IIntegrationEventPublisher publisher)
    : INotificationHandler<TaskCreatedDomainEvent>
{
    private readonly IIntegrationEventPublisher _publisher = publisher;

    public async ValueTask Handle(TaskCreatedDomainEvent n, CancellationToken ct) =>
        await _publisher.PublishAllAsync(
            UserActionNotification.Build(
                sourceModule: "Srm",

                // The assignee's LOCAL user id, passed through untouched. InAppNotificationChannel resolves it
                // to the Keycloak subject itself, because AppHub groups connections by `sub` — and that channel
                // carries the post-mortem of the alternative: it once accepted either format and used
                // Guid.TryParse to tell them apart, which cannot work because Keycloak subjects are
                // GUID-shaped too. Its contract is now strict, so pre-resolving here would be the bug again.
                recipientUserId: n.AssigneeUserId,

                subject: "A task was assigned to you",
                body: $"You have been assigned the task \"{n.Title}\".",
                emailTemplateKey: "srm.task-assigned",
                metadata: new Dictionary<string, string>
                {
                    ["EntityType"] = "Task",
                    ["EntityId"] = n.TaskId.ToString(),
                    ["Title"] = n.Title,
                    ["ActionUrl"] = $"/tasks/{n.TaskId}",
                }),
            ct);
}

/// <summary>
/// Tells the NEW assignee a task moved to them. The previous assignee is deliberately not notified —
/// notifications here are forward-looking, they tell the person who now has the work — and a user who
/// reassigns a task to themselves is notified like any other assignee. Same pair shape as creation; only the
/// copy and the template key differ.
/// </summary>
public sealed class TaskReassignedNotificationDomainEventHandler(IIntegrationEventPublisher publisher)
    : INotificationHandler<TaskReassignedDomainEvent>
{
    private readonly IIntegrationEventPublisher _publisher = publisher;

    public async ValueTask Handle(TaskReassignedDomainEvent n, CancellationToken ct) =>
        await _publisher.PublishAllAsync(
            UserActionNotification.Build(
                sourceModule: "Srm",
                recipientUserId: n.NewAssigneeUserId,
                subject: "A task was reassigned to you",
                body: $"You have been assigned the task \"{n.Title}\".",
                emailTemplateKey: "srm.task-reassigned",
                metadata: new Dictionary<string, string>
                {
                    ["EntityType"] = "Task",
                    ["EntityId"] = n.TaskId.ToString(),
                    ["Title"] = n.Title,
                    ["ActionUrl"] = $"/tasks/{n.TaskId}",
                }),
            ct);
}
