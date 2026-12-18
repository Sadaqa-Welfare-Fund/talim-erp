using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

/// <summary>
/// ProgramArea catalogue aggregate — editable reference data. Identified by a unique <see cref="Name"/>
/// (case-insensitive), carries an optional <see cref="Description"/>, and an <see cref="IsActive"/> flag so
/// a retired program area stays for historical reference. Audit columns are stamped centrally; name
/// uniqueness is enforced by the application layer and a unique index.
/// </summary>
public sealed class ProgramArea : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 120;

    /// <summary>Bounds the optional <see cref="Description"/> column, on the same terms.</summary>
    public const int MaxDescriptionLength = 1000;

    private ProgramArea()
    {
    }

    private ProgramArea(string name, string? description, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }

    public static ProgramArea Create(string name, string? description = null, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);

        return new ProgramArea(name.Trim(), Normalize(description), isActive);
    }

    public void Update(string name, string? description, bool isActive)
    {
        Guard.Against.NullOrWhiteSpace(name);

        Name = name.Trim();
        Description = Normalize(description);
        IsActive = isActive;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    private static string? Normalize(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
