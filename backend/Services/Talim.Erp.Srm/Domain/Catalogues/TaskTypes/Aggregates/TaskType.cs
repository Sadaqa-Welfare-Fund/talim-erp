using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

/// <summary>
/// TaskType catalogue aggregate — editable reference data classifying what kind of work a task is (To-do,
/// Call, Meeting, Review, …). Identified by a unique <see cref="Name"/> (case-insensitive) with an
/// <see cref="IsActive"/> flag so a retired type stays for historical reference. Audit columns are stamped
/// centrally; name uniqueness is enforced by the application layer and a unique index. Same shape as
/// <c>ProjectType</c>: a label an admin curates at runtime, not a <c>SmartEnum</c> (nothing reads it and
/// decides — a task's <em>status</em> and <em>priority</em> are the ones that do, and those stay SmartEnums).
/// </summary>
public sealed class TaskType : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 200;

    private TaskType()
    {
    }

    private TaskType(string name, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static TaskType Create(string name, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);

        return new TaskType(name.Trim(), isActive);
    }

    public void Update(string name, bool isActive)
    {
        Guard.Against.NullOrWhiteSpace(name);

        Name = name.Trim();
        IsActive = isActive;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
