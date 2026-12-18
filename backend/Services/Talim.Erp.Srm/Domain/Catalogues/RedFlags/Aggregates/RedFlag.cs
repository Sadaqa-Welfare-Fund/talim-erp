using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

/// <summary>
/// RedFlag catalogue aggregate — editable reference data naming a concern raised against a partner
/// (Financial Irregularity, Compliance Issue, …). Identified by a unique <see cref="Name"/>
/// (case-insensitive) with an <see cref="IsActive"/> flag so a retired flag stays for historical reference on
/// partners already carrying it. Audit columns are stamped centrally; name uniqueness is enforced by the
/// application layer and a unique index.
/// </summary>
public sealed class RedFlag : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 120;

    private RedFlag()
    {
    }

    private RedFlag(string name, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static RedFlag Create(string name, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);

        return new RedFlag(name.Trim(), isActive);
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
