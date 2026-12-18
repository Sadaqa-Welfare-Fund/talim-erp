using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

/// <summary>
/// Tag catalogue aggregate — a curated, reusable taxonomy label an SRM record can be tagged with. Identified
/// by a unique <see cref="Name"/> (case-insensitive) with an <see cref="IsActive"/> flag so a retired tag
/// stays readable on the records that already carry it without being offered for new selections. Same shape
/// as <c>ProjectType</c>, deliberately: a label an admin curates, not a <c>SmartEnum</c>.
/// <para>
/// Named generically rather than <c>TaskTag</c>: under the house's link-child convention
/// (<c>&lt;Aggregate&gt;&lt;Catalogue&gt;</c>, as in <c>ContactLanguage</c>) the task-side link child is what
/// takes the <c>TaskTag</c> name. Carries no slug or code — every catalogue in this module is name-unique and
/// referenced by Guid id.
/// </para>
/// </summary>
public sealed class Tag : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 200;

    private Tag()
    {
    }

    private Tag(string name, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static Tag Create(string name, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);

        return new Tag(name.Trim(), isActive);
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
