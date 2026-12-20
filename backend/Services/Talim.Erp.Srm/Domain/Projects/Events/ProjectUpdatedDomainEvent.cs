using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Projects.Events;

/// <summary>
/// A project was edited through the full-replace update. Carries the names of the fields that moved and no
/// values; an empty list says detection could not see what moved — an owned value object such as the project's
/// period — rather than that nothing changed. See <c>UpdatedFields</c>.
/// </summary>
public sealed class ProjectUpdatedDomainEvent : DomainEventBase
{
    public ProjectUpdatedDomainEvent(
        Guid projectId, IReadOnlyList<string> changedFields, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ProjectId = projectId;
        ChangedFields = changedFields;
    }

    public Guid ProjectId { get; }

    /// <summary>The property identifiers that changed. See the type remarks.</summary>
    public IReadOnlyList<string> ChangedFields { get; }
}
