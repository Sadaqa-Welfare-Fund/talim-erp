using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Tasks.Enums;

/// <summary>An ordered priority scale (Low &lt; Medium &lt; High &lt; Urgent) — the ProjectPriority shape.
/// Named <c>TaskItemPriority</c> to stay paired with <see cref="TaskItemStatus"/>, which had to avoid the BCL's
/// <c>TaskStatus</c>; the wire name is <c>taskPriority</c> either way.</summary>
public sealed class TaskItemPriority : SmartEnum<TaskItemPriority>, ICatalogue
{
    public static readonly TaskItemPriority Low = new(nameof(Low), "Low", 1);
    public static readonly TaskItemPriority Medium = new(nameof(Medium), "Medium", 2);
    public static readonly TaskItemPriority High = new(nameof(High), "High", 3);
    public static readonly TaskItemPriority Urgent = new(nameof(Urgent), "Urgent", 4);

    private TaskItemPriority(string name, string displayName, int value) : base(name, value) => DisplayName = displayName;

    public string Id => Name;
    public string DisplayName { get; }
}
