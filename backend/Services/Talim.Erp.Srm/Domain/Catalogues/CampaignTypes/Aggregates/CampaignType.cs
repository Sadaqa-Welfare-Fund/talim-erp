using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

/// <summary>
/// CampaignType catalogue aggregate — editable reference data classifying a campaign (Fundraising, Awareness,
/// Emergency Relief, …). Identified by a unique <see cref="Name"/> (case-insensitive) with an
/// <see cref="IsActive"/> flag. Carries a 3-letter uppercase <see cref="Code"/> (unique, admin-entered) that
/// composes the project code (`2026-RAM-YEM-01`). Audit columns are stamped centrally.
/// </summary>
public sealed class CampaignType : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 200;

    private CampaignType()
    {
    }

    private CampaignType(string name, string code, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        Code = code;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static CampaignType Create(string name, string code, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);
        return new CampaignType(name.Trim(), NormalizeCode(code), isActive);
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

    /// <summary>A campaign-type code is exactly three ASCII letters, stored uppercase (composes the project code).</summary>
    private static string NormalizeCode(string code)
    {
        Guard.Against.NullOrWhiteSpace(code);
        var trimmed = code.Trim().ToUpperInvariant();
        if (trimmed.Length != 3 || !trimmed.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("A campaign-type code must be exactly three letters.", nameof(code));
        }
        return trimmed;
    }
}
