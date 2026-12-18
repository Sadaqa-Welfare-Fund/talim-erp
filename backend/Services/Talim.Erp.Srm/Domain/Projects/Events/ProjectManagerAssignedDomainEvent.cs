using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

/// <summary>
/// A project's manager was set or changed to a real user — at creation or through an edit. Raised only for a
/// genuine non-empty assignment: clearing the manager, keeping the same one, or an empty Guid raise nothing.
/// Carries what its handlers describe from, never loading the aggregate back: the new manager for the
/// notification, the title so a handler can name the project, and the previous manager because the event is
/// the only place it survives (the activity log's prose carries no ids).
/// </summary>
public sealed class ProjectManagerAssignedDomainEvent : DomainEventBase
{
    public ProjectManagerAssignedDomainEvent(
        Guid projectId,
        DateTimeOffset occurredOnUtc,
        Guid? previousManagerUserId,
        Guid newManagerUserId,
        string title)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
        PreviousManagerUserId = previousManagerUserId;
        NewManagerUserId = newManagerUserId;
        Title = title;
    }

    public Guid ProjectId { get; }

    /// <summary>Who managed the project before, if anyone. No handler consumes it today; carried because
    /// adding it later would be a breaking event change.</summary>
    public Guid? PreviousManagerUserId { get; }

    /// <summary>Who manages the project now — the notification's recipient.</summary>
    public Guid NewManagerUserId { get; }

    /// <summary>The project's title, already trimmed. Carried so a handler can name the project rather than
    /// an identifier.</summary>
    public string Title { get; }
}
