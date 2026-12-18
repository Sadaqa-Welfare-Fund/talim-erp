using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

/// <summary>
/// City catalogue aggregate — editable reference data naming a city of one country. Like the assessment
/// criterion it is owned by a parent: a city is meaningless without its country, so <see cref="CountryId"/>
/// is required at creation and never changes. <see cref="Name"/> is unique (case-insensitive) <em>within</em>
/// its country rather than globally — Springfield exists in more than one country and each is its own row.
/// There is no code field: cities carry no ISO-style short code worth canonicalising, so bulk creation is the
/// pure skip-on-name flavour. An <see cref="IsActive"/> flag retires a city; there is no delete, so an
/// address or project already referencing it always resolves. Audit columns are stamped centrally; name
/// uniqueness is enforced by the application layer and a composite unique index.
/// <para>
/// There is deliberately no <c>Activate</c>/<c>Deactivate</c> pair — the active state moves through
/// <see cref="Update"/>, the shape the update endpoint actually uses (the criterion catalogue records the
/// same decision).
/// </para>
/// </summary>
public sealed class City : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 120;

    private City()
    {
    }

    private City(Guid countryId, string name, bool isActive)
    {
        Id = Guid.NewGuid();
        CountryId = countryId;
        Name = name;
        IsActive = isActive;
    }

    /// <summary>The country this city belongs to (FK to the Countries catalogue). Required, and immutable by
    /// design: <see cref="Update"/> does not touch it and no setter exposes it. Cities lack the criterion's
    /// downstream-artefact argument, but a mutable parent FK would be the catalogue family's first, and a
    /// mis-filed city has a cheap correction — retire it and recreate under the right country. Revisable when
    /// a real need appears.</summary>
    public Guid CountryId { get; private set; }

    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static City Create(Guid countryId, string name, bool isActive = true)
    {
        Guard.Against.Default(countryId);
        Guard.Against.NullOrWhiteSpace(name);

        return new City(countryId, name.Trim(), isActive);
    }

    /// <summary>Full-replaces the editable fields. <see cref="CountryId"/> is not among them.</summary>
    public void Update(string name, bool isActive)
    {
        Guard.Against.NullOrWhiteSpace(name);

        Name = name.Trim();
        IsActive = isActive;
    }
}
