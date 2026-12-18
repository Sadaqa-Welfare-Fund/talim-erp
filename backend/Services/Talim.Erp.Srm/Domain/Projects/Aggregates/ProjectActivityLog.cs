using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common;

namespace Talim.Erp.Srm.Domain.Projects.Aggregates;

/// <summary>
/// An append-only entry in a project's activity log — one row per Project domain event. Written by the event
/// handlers, never mutated. The actor and the write time come from the central audit columns (<c>CreatedBy</c>,
/// <c>CreatedOnUtc</c>), stamped by the interceptor; <see cref="OccurredOnUtc"/> is the moment the logged event
/// occurred, carried from the event so the domain reads no clock.
/// </summary>
public sealed class ProjectActivityLog : AuditableEntity, IAggregateRoot, IActivityLogEntry
{
    /// <summary>Bounds the <see cref="Description"/> column; the factory truncates to it so a composed
    /// description can never overflow. Slice-local — the max guards this log's own column, not a house rule.</summary>
    public const int MaxDescriptionLength = 500;

    private ProjectActivityLog()
    {
    }

    public Guid ProjectId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public DateTimeOffset OccurredOnUtc { get; private set; }

    /// <summary>Creates a log entry from an event's data. The description is truncated to the bounded maximum so
    /// no handler has to guard length. <paramref name="occurredOnUtc"/> is the event's timestamp.</summary>
    public static ProjectActivityLog Create(
        Guid projectId, string action, string description, DateTimeOffset occurredOnUtc)
    {
        Guard.Against.Default(projectId);
        Guard.Against.NullOrWhiteSpace(action);
        Guard.Against.Null(description);

        return new ProjectActivityLog
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Action = action,
            Description = description.Length > MaxDescriptionLength ? description[..MaxDescriptionLength] : description,
            OccurredOnUtc = occurredOnUtc,
        };
    }
}
