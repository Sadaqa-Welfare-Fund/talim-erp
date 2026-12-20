using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Tasks.Enums;

/// <summary>
/// A task's progress state. Born <see cref="Pending"/>; it will move only through the aggregate's guarded
/// transitions, which arrive with <c>add-task-status-machine</c>.
/// <para>
/// There is deliberately no <c>Blocked</c> member. Blocking is an <em>orthogonal</em> axis — an impediment that
/// stops the work advancing without changing where it is — modelled as a boolean with its own reason and actor,
/// the way <c>Project.IsPaused</c> is. Folding it in here would lose the state a task returns to when the
/// impediment clears, which is exactly the question the legacy free dropdown never had to answer.
/// </para>
/// <para>
/// Named <c>TaskItemStatus</c> for the same reason the aggregate is <c>TaskItem</c>: the BCL already owns
/// <c>System.Threading.Tasks.TaskStatus</c>, and the shorter name is ambiguous in any file that imports this
/// namespace. The wire name is unaffected — the directory key is <c>taskStatus</c> and the members keep their
/// own names.
/// </para>
/// </summary>
public sealed class TaskItemStatus : SmartEnum<TaskItemStatus>, ICatalogue
{
    public static readonly TaskItemStatus Pending = new(nameof(Pending), "Pending", 1);
    public static readonly TaskItemStatus InProgress = new(nameof(InProgress), "In Progress", 2);
    public static readonly TaskItemStatus Completed = new(nameof(Completed), "Completed", 3);
    public static readonly TaskItemStatus Cancelled = new(nameof(Cancelled), "Cancelled", 4);

    private TaskItemStatus(string name, string displayName, int value) : base(name, value) => DisplayName = displayName;

    public string Id => Name;
    public string DisplayName { get; }
}
