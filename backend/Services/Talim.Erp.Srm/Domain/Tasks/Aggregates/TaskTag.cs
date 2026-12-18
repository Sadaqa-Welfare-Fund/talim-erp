using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Tasks.Aggregates;

/// <summary>
/// A task ↔ tag reference — a link child entity of the TaskItem aggregate carrying only the foreign-key id
/// (reference-by-id; TaskItem never navigates into the Tag aggregate). Persisted in its own join table with an
/// FK to the Tags table, giving referential integrity. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class TaskTag : TagLink
{
    private TaskTag()
    {
    }

    public TaskTag(Guid tagId)
        : base(tagId)
    {
    }
}
