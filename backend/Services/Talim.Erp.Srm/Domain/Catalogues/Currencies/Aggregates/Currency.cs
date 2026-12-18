using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

/// <summary>
/// Currency catalogue aggregate — the ISO 4217 currencies the org operates in (USD, AUD, PKR, YER, …). The
/// natural key is the 3-letter uppercase <see cref="Code"/>, unique; a project references a currency by its Guid
/// id, not by code. <see cref="IsActive"/> keeps a retired currency for historical reference.
/// </summary>
public sealed class Currency : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 100;

    private Currency()
    {
    }

    private Currency(string code, string name, bool isActive)
    {
        Id = Guid.NewGuid();
        Code = code;
        Name = name;
        IsActive = isActive;
    }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static Currency Create(string code, string name, bool isActive = true)
    {
        var normalizedCode = NormalizeCode(code);
        Guard.Against.NullOrWhiteSpace(name);
        return new Currency(normalizedCode, name.Trim(), isActive);
    }

    public void Update(string code, string name, bool isActive)
    {
        var normalizedCode = NormalizeCode(code);
        Guard.Against.NullOrWhiteSpace(name);
        Code = normalizedCode;
        Name = name.Trim();
        IsActive = isActive;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    /// <summary>A currency code is exactly three ASCII letters, stored uppercase (ISO 4217).</summary>
    private static string NormalizeCode(string code)
    {
        Guard.Against.NullOrWhiteSpace(code);
        var trimmed = code.Trim().ToUpperInvariant();
        if (trimmed.Length != 3 || !trimmed.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("A currency code must be exactly three letters (ISO 4217).", nameof(code));
        }
        return trimmed;
    }
}
