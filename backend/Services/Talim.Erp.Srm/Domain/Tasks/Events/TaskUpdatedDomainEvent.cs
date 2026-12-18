using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Events;

/// <summary>
/// A task was edited through the full-replace update.
/// <para>
/// The status is absent from this by construction rather than by filtering: a task's progress moves only
/// through its own guarded transitions, never as a side effect of an edit, so <c>Update</c> cannot touch it and
/// no detection can report it here.
/// </para>
/// <para>
/// Carries the names of the fields that moved and no values; an empty list says detection could not see what
/// moved — the tag references, for instance — rather than that nothing changed. See <c>UpdatedFields</c>.
/// </para>
/// </summary>
public sealed class TaskUpdatedDomainEvent : DomainEventBase
{
    public TaskUpdatedDomainEvent(
        Guid taskId, IReadOnlyList<string> changedFields, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        TaskId = taskId;
        ChangedFields = changedFields;
    }

    public Guid TaskId { get; }

    /// <summary>The property identifiers that changed. See the type remarks.</summary>
    public IReadOnlyList<string> ChangedFields { get; }
}
