using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

/// <summary>
/// Country catalogue aggregate — editable reference data naming the countries the org operates in (Yemen,
/// Pakistan, …). Identified by a unique <see cref="Name"/> (case-insensitive) with an
/// <see cref="IsActive"/> flag so a retired country stays for historical reference. Carries a 3-letter
/// uppercase <see cref="Code"/> (unique, admin-entered) — the ISO 3166-1 alpha-3 code (YEM) that composes the
/// project code. Audit columns are stamped centrally.
/// </summary>
public sealed class Country : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 120;

    private Country()
    {
    }

    private Country(string name, string code, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        Code = code;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static Country Create(string name, string code, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);
        return new Country(name.Trim(), NormalizeCode(code), isActive);
    }

    public void Update(string name, string code, bool isActive)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Name = name.Trim();
        Code = NormalizeCode(code);
        IsActive = isActive;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    /// <summary>A country code is the ISO 3166-1 alpha-3, three letters, stored uppercase.</summary>
    private static string NormalizeCode(string code)
    {
        Guard.Against.NullOrWhiteSpace(code);
        var trimmed = code.Trim().ToUpperInvariant();
        if (trimmed.Length != 3 || !trimmed.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("A country code must be exactly three letters.", nameof(code));
        }
        return trimmed;
    }
}
