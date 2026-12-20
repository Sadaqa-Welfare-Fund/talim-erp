using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.Partners.Aggregates;

/// <summary>
/// A partner ↔ program-area reference tagged with the role it plays — a link child entity of the Partner
/// aggregate carrying only the foreign-key id plus the role (reference-by-id; Partner never navigates into
/// the ProgramArea aggregate). Persisted in its own join table keyed by (partner, program area, role).
/// </summary>
public sealed class PartnerProgramArea
{
    private PartnerProgramArea()
    {
    }

    public PartnerProgramArea(Guid programAreaId, ProgramAreaRole role)
    {
        ProgramAreaId = programAreaId;
        Role = role;
    }

    public Guid ProgramAreaId { get; private set; }

    // SmartEnum reference type; EF materialises it through the name converter.
    public ProgramAreaRole Role { get; private set; } = null!;
}
